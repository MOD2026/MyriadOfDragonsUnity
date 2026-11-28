using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// Pack Open runtime presentation: opening animation timeline, sequential reveal, final state,
    /// Skip + reduced-motion static fallback, and safe teardown/replay/reopen. Uses existing pack
    /// receipt data only (no invented rewards/prices/currencies).
    /// </summary>
    public class PackOpenRuntimePresentationTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratchSaveDir;
        private bool _reduceMotionBefore;

        [SetUp]
        public void SetUp()
        {
            _reduceMotionBefore = MotionPolicy.ReduceMotion;
            MotionPolicy.ReduceMotion = false;
            CollectionPackReceiptService.ClearCommittedReceiptsForTests();
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MoDPackOpenRuntime_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
            var db = new GameObject("CardDatabase_PackOpenRuntime");
            _spawned.Add(db);
            db.AddComponent<CardDatabase>().Initialize();
        }

        [TearDown]
        public void TearDown()
        {
            MotionPolicy.ReduceMotion = _reduceMotionBefore;
            CollectionPackReceiptService.ClearCommittedReceiptsForTests();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            foreach (GameObject go in _spawned) if (go != null) Object.DestroyImmediate(go);
            _spawned.Clear();
            GameObject canvas = GameObject.Find("ShopCanvas");
            if (canvas != null) Object.DestroyImmediate(canvas);
        }

        private ShopPresenter OpenShop(int gems = 5000)
        {
            var profile = new PlayerProfile { gems = gems };
            CollectionSchemaMigration.Apply(profile);
            var go = new GameObject("ShopPackOpenRuntimeHarness");
            _spawned.Add(go);
            var shop = go.AddComponent<ShopPresenter>();
            shop.Initialize(profile, onBackToHome: null);
            return shop;
        }

        private static Transform ShopCanvas() => GameObject.Find("ShopCanvas").transform;

        private static int OverlayCount(Transform shopCanvas) =>
            shopCanvas.Cast<Transform>().Count(t => t.name.StartsWith(PackOpenOverlayPresenter.OverlayRootName));

        // ---- opening animation (pure timeline) ----

        [Test]
        public void ChestTimeline_VisiblyAnimates_ThenEndsHidden()
        {
            PackOpenRevealRunner.EvaluateChest(0f, out float s0, out float r0, out float a0);
            Assert.AreEqual((1f, 0f, 1f), (s0, r0, a0), "starts at rest, fully visible");

            var rotations = new HashSet<float>();
            var scales = new HashSet<float>();
            for (float t = 0.05f; t < PackOpenRevealRunner.ChestOpenSeconds; t += 0.05f)
            {
                PackOpenRevealRunner.EvaluateChest(t, out float s, out float r, out _);
                rotations.Add(Mathf.Round(r * 1000f));
                scales.Add(Mathf.Round(s * 1000f));
            }
            Assert.Greater(rotations.Count, 5, "the pack must visibly wobble");
            Assert.Greater(scales.Count, 5, "the pack must visibly scale/burst");

            PackOpenRevealRunner.EvaluateChest(PackOpenRevealRunner.ChestOpenSeconds, out float sE, out _, out float aE);
            Assert.AreEqual(0f, aE, 0.0001f, "the burst ends fully faded");
            Assert.Greater(sE, s0, "the burst ends larger than it started");

            float previousAlpha = 1f;
            for (float t = PackOpenRevealRunner.ChestOpenSeconds * 0.5f; t <= PackOpenRevealRunner.ChestOpenSeconds; t += 0.02f)
            {
                PackOpenRevealRunner.EvaluateChest(t, out _, out _, out float a);
                Assert.LessOrEqual(a, previousAlpha + 0.0001f, "alpha never rises during the burst");
                previousAlpha = a;
            }
        }

        [Test]
        public void Phases_RunAnticipationOpeningBurstSettle_InOrder_AndAnticipationIsStillAndCrouched()
        {
            var seen = new List<PackOpenRevealRunner.PresentationPhase>();
            for (float t = 0f; t <= PackOpenRevealRunner.ChestOpenSeconds + 0.05f; t += 0.01f)
            {
                PackOpenRevealRunner.PresentationPhase p = PackOpenRevealRunner.PhaseAt(t);
                if (seen.Count == 0 || seen[seen.Count - 1] != p) seen.Add(p);
            }
            CollectionAssert.AreEqual(new[]
            {
                PackOpenRevealRunner.PresentationPhase.Anticipation, PackOpenRevealRunner.PresentationPhase.Opening,
                PackOpenRevealRunner.PresentationPhase.Burst, PackOpenRevealRunner.PresentationPhase.Settle
            }, seen);

            float mid = PackOpenRevealRunner.ChestAnticipationEnd * 0.9f;
            PackOpenRevealRunner.EvaluateChest(mid, out float scale, out float rot, out float alpha);
            Assert.AreEqual(PackOpenRevealRunner.ChestFrame.Closed, PackOpenRevealRunner.ChestFrameAt(mid));
            Assert.AreEqual(0f, rot, 0.0001f);
            Assert.Less(scale, 1f);
            Assert.AreEqual(1f, alpha, 0.0001f);
            Assert.Greater(PackOpenRevealRunner.RevealSettleSeconds, 0f);
        }

        [Test]
        public void ChestFrames_ProgressClosedThenOpeningThenBurst_OverTheTimeline()
        {
            Assert.AreEqual(PackOpenRevealRunner.ChestFrame.Closed, PackOpenRevealRunner.ChestFrameAt(0f));
            Assert.AreEqual(PackOpenRevealRunner.ChestFrame.Opening, PackOpenRevealRunner.ChestFrameAt(0.3f));
            Assert.AreEqual(PackOpenRevealRunner.ChestFrame.Burst, PackOpenRevealRunner.ChestFrameAt(PackOpenRevealRunner.ChestOpenSeconds));
            var seen = new List<PackOpenRevealRunner.ChestFrame>();
            for (float t = 0f; t <= PackOpenRevealRunner.ChestOpenSeconds; t += 0.02f)
            {
                PackOpenRevealRunner.ChestFrame f = PackOpenRevealRunner.ChestFrameAt(t);
                if (seen.Count == 0 || seen[seen.Count - 1] != f) seen.Add(f);
            }
            CollectionAssert.AreEqual(new[] { PackOpenRevealRunner.ChestFrame.Closed, PackOpenRevealRunner.ChestFrame.Opening, PackOpenRevealRunner.ChestFrame.Burst }, seen,
                "frames advance in order and never go backwards");
        }

        [Test]
        public void Overlay_BuildsAChestFromExistingPackArt_NeverRaycastable()
        {
            ShopPresenter shop = OpenShop();
            Assert.IsTrue(shop.PurchaseForTests(CollectionPackCatalog.ScoutCacheSkuId));
            Transform chest = PackOpenOverlayPresenter.ChestForTests(ShopCanvas());
            Assert.IsNotNull(chest, "the pack's approved product art should drive the opening visual");
            Assert.IsFalse(chest.GetComponent<Image>().raycastTarget, "the chest must never intercept input");
            Assert.IsFalse(chest.GetComponent<CanvasGroup>().blocksRaycasts);
        }

        // ---- sequential reveal + final state ----

        [Test]
        public void Reveal_IsSequential_AndEndsInTheFinalState()
        {
            ShopPresenter shop = OpenShop();
            Assert.IsTrue(shop.PurchaseForTests(CollectionPackCatalog.ScoutCacheSkuId));
            PackOpenRevealRunner runner = shop.PackRevealRunnerForTests;
            Assert.IsFalse(runner.IsCompleteForTests);
            Button cont = ShopCanvas().Find("PackOpenOverlay/PackOpenDim/ModalPanel/BtnContinue").GetComponent<Button>();
            Assert.IsFalse(cont.interactable, "Continue stays locked until the reveal finishes");

            int last = runner.CountVisibleTilesForTests();
            while (runner.RevealNextForTests())
            {
                int now = runner.CountVisibleTilesForTests();
                Assert.AreEqual(last + 1, now, "cards reveal one at a time");
                last = now;
            }

            Assert.IsTrue(runner.IsCompleteForTests);
            Assert.IsTrue(cont.interactable, "final state: Continue unlocked");
            Assert.IsFalse(ShopCanvas().Find("PackOpenOverlay/PackOpenDim/ModalPanel/TapToRevealNext").gameObject.activeSelf);
            Assert.IsFalse(PackOpenOverlayPresenter.SkipButtonForTests(ShopCanvas()).gameObject.activeSelf, "Skip retires at the final state");
        }

        // ---- Skip + reduced motion ----

        [Test]
        public void Skip_JumpsToTheFinalState_AndCompletesExactlyOnce()
        {
            ShopPresenter shop = OpenShop();
            Assert.IsTrue(shop.PurchaseForTests(CollectionPackCatalog.ScoutCacheSkuId));
            PackOpenRevealRunner runner = shop.PackRevealRunnerForTests;
            Button skip = PackOpenOverlayPresenter.SkipButtonForTests(ShopCanvas());
            Assert.IsNotNull(skip);
            Assert.IsTrue(skip.interactable && skip.gameObject.activeSelf, "Skip is available while revealing");

            skip.onClick.Invoke();

            Assert.AreEqual(runner.TotalTilesForTests, runner.CountVisibleTilesForTests(), "every card is visible after Skip");
            Assert.IsTrue(runner.IsCompleteForTests);
            Assert.IsFalse(runner.ChestVisibleForTests);
            Button cont = ShopCanvas().Find("PackOpenOverlay/PackOpenDim/ModalPanel/BtnContinue").GetComponent<Button>();
            Assert.IsTrue(cont.interactable);

            runner.Skip(); // a second Skip must be inert
            Assert.IsTrue(runner.IsCompleteForTests);
        }

        [Test]
        public void ReducedMotion_ShowsTheFinalStateImmediately_WithTheStaticMarkerAndNoAnimationPending()
        {
            MotionPolicy.ReduceMotion = true;
            ShopPresenter shop = OpenShop();
            Assert.IsTrue(shop.PurchaseForTests(CollectionPackCatalog.ScoutCacheSkuId));
            PackOpenRevealRunner runner = shop.PackRevealRunnerForTests;

            Assert.AreEqual(runner.TotalTilesForTests, runner.CountVisibleTilesForTests(), "all cards static-visible at once");
            Assert.IsTrue(runner.IsCompleteForTests);
            Assert.IsFalse(runner.IsOpeningForTests);
            Assert.IsTrue(runner.ChestVisibleForTests, "reduced motion holds the packaged static marker (no animation)");
            Assert.AreSame(Resources.Load<Sprite>(PackOpenOverlayPresenter.ChestStaticPath), runner.CurrentChestSpriteForTests);
            Assert.IsEmpty(ShopCanvas().GetComponentsInChildren<Animator>(true));
            Assert.IsEmpty(ShopCanvas().GetComponentsInChildren<Animation>(true));
            Button cont = ShopCanvas().Find("PackOpenOverlay/PackOpenDim/ModalPanel/BtnContinue").GetComponent<Button>();
            Assert.IsTrue(cont.interactable);
        }

        // ---- input ----

        [Test]
        public void Input_OnlyRealControlsAreRaycastTargets_AndDecorationNeverIntercepts()
        {
            ShopPresenter shop = OpenShop();
            Assert.IsTrue(shop.PurchaseForTests(CollectionPackCatalog.ScoutCacheSkuId));
            Transform overlay = ShopCanvas().Find(PackOpenOverlayPresenter.OverlayRootName);

            foreach (Graphic g in overlay.GetComponentsInChildren<Graphic>(true))
            {
                if (!g.raycastTarget) continue;
                bool isControl = g.GetComponentInParent<Button>() != null;
                bool isModalBacking = g.name == "PackOpenDim" || g.name == "ModalPanel";
                bool isTile = g.GetComponentInParent<CanvasGroup>() != null && g.transform.IsChildOf(PackOpenOverlayPresenter.DrawContentForTests(ShopCanvas()));
                Assert.IsTrue(isControl || isModalBacking || isTile, $"'{g.name}' intercepts input but is neither a control, the modal backing, nor a card tile");
            }

            Assert.IsFalse(PackOpenOverlayPresenter.ChestForTests(ShopCanvas()).GetComponent<Image>().raycastTarget);
        }

        // ---- lifecycle ----

        [Test]
        public void Reopen_NeverStacksADuplicateShell_AndDestroysTheStaleOne()
        {
            ShopPresenter shop = OpenShop();
            Assert.IsTrue(shop.PurchaseForTests(CollectionPackCatalog.SingleSigilSkuId));
            Transform canvas = ShopCanvas();
            Assert.AreEqual(1, OverlayCount(canvas));
            GameObject first = canvas.Find(PackOpenOverlayPresenter.OverlayRootName).gameObject;

            Assert.IsTrue(shop.PurchaseForTests(CollectionPackCatalog.ScoutCacheSkuId));
            Assert.AreEqual(1, OverlayCount(canvas), "a second open replaces the overlay, never duplicates it");
            Assert.IsTrue(first == null, "the stale reveal shell must be destroyed");
            Assert.AreEqual(1, canvas.GetComponentsInChildren<PackOpenRevealRunner>(true).Length, "exactly one reveal runner alive");
        }

        [Test]
        public void Dismiss_DestroysEverything_AndReplayBuildsAFreshCompleteOverlay()
        {
            ShopPresenter shop = OpenShop();
            Assert.IsTrue(shop.PurchaseForTests(CollectionPackCatalog.ScoutCacheSkuId));
            Transform canvas = ShopCanvas();
            PackOpenRevealRunner firstRunner = shop.PackRevealRunnerForTests;

            PackOpenOverlayPresenter.Dismiss(canvas);
            Assert.AreEqual(0, OverlayCount(canvas));
            Assert.IsTrue(firstRunner == null, "the reveal runner is destroyed with its overlay");
            Assert.IsEmpty(canvas.GetComponentsInChildren<PackOpenRevealRunner>(true));
            Assert.IsNull(PackOpenOverlayPresenter.ChestForTests(canvas));

            // Replay: the same pack result shown again builds a clean, full-state overlay.
            Assert.IsTrue(shop.PurchaseForTests(CollectionPackCatalog.ScoutCacheSkuId));
            PackOpenRevealRunner second = shop.PackRevealRunnerForTests;
            Assert.IsNotNull(second);
            Assert.AreEqual(1, second.RevealedCountForTests, "a replay starts at the first reveal, not stale state");
            Assert.AreEqual(1, OverlayCount(canvas));
        }

        [Test]
        public void TearingDownMidReveal_NeverFiresACompletionIntoADestroyedOverlay()
        {
            ShopPresenter shop = OpenShop();
            Assert.IsTrue(shop.PurchaseForTests(CollectionPackCatalog.ScoutCacheSkuId));
            PackOpenRevealRunner runner = shop.PackRevealRunnerForTests;
            Transform canvas = ShopCanvas();

            PackOpenOverlayPresenter.Dismiss(canvas);

            Assert.DoesNotThrow(() => runner.Skip(), "a late Skip on a destroyed runner must be inert");
            Assert.DoesNotThrow(() => runner.RequestRevealNext());
            Assert.AreEqual(0, OverlayCount(canvas));
        }
    }
}
