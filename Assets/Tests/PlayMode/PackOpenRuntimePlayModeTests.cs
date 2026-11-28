using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Cards;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// PlayMode proof that the Pack Open opening/reveal COROUTINE really runs: the packaged chest
    /// frames swap closed -> opening -> burst, tiles stay hidden during the opening, then reveal
    /// sequentially to the final state; Skip and reduced motion settle immediately; teardown and
    /// reopen are safe. (EditMode cannot run coroutines, so it only pins the pure timeline.)
    /// </summary>
    public class PackOpenRuntimePlayModeTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratchSaveDir;
        private bool _reduceBefore;

        [SetUp]
        public void SetUp()
        {
            _reduceBefore = MotionPolicy.ReduceMotion;
            MotionPolicy.ReduceMotion = false;
            CollectionPackReceiptService.ClearCommittedReceiptsForTests();
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MoDPackOpenPlay_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
            var db = new GameObject("CardDatabase_PackOpenPlay");
            _spawned.Add(db);
            db.AddComponent<CardDatabase>().Initialize();
        }

        [TearDown]
        public void TearDown()
        {
            MotionPolicy.ReduceMotion = _reduceBefore;
            CollectionPackReceiptService.ClearCommittedReceiptsForTests();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            foreach (GameObject go in _spawned) if (go != null) Object.Destroy(go);
            _spawned.Clear();
            GameObject canvas = GameObject.Find("ShopCanvas");
            if (canvas != null) Object.Destroy(canvas);
        }

        private ShopPresenter OpenShop()
        {
            var profile = new PlayerProfile { gems = 5000 };
            CollectionSchemaMigration.Apply(profile);
            var go = new GameObject("ShopPackOpenPlayHarness");
            _spawned.Add(go);
            var shop = go.AddComponent<ShopPresenter>();
            shop.Initialize(profile, onBackToHome: null);
            return shop;
        }

        private static Transform ShopCanvas() => GameObject.Find("ShopCanvas").transform;

        private static int LiveOverlayCount() =>
            ShopCanvas().Cast<Transform>().Count(t => t.name == PackOpenOverlayPresenter.OverlayRootName);

        private static Sprite Res(string path) => Resources.Load<Sprite>(path);

        [Test]
        public void PackagedChestFrames_AreImported()
        {
            Assert.IsNotNull(Res(PackOpenOverlayPresenter.ChestClosedPath));
            Assert.IsNotNull(Res(PackOpenOverlayPresenter.ChestOpeningPath));
            Assert.IsNotNull(Res(PackOpenOverlayPresenter.ChestBurstPath));
            Assert.IsNotNull(Res(PackOpenOverlayPresenter.ChestStaticPath));
            Assert.IsNotNull(Res(PackOpenOverlayPresenter.ChestFallbackPath));
        }

        [UnityTest]
        public IEnumerator OpeningCoroutine_SwapsClosedOpeningBurst_ThenRevealsSequentially_ToTheFinalState()
        {
            ShopPresenter shop = OpenShop();
            Assert.IsTrue(shop.PurchaseForTests(CollectionPackCatalog.ScoutCacheSkuId));
            PackOpenRevealRunner runner = shop.PackRevealRunnerForTests;
            Transform canvas = ShopCanvas();

            Assert.IsTrue(runner.IsOpeningForTests, "opening phase starts immediately in Play Mode");
            Assert.IsTrue(runner.ChestVisibleForTests, "the chest is visibly on screen");
            Assert.AreEqual(0, runner.CountVisibleTilesForTests(), "no card is visible during the opening");
            Assert.AreSame(Res(PackOpenOverlayPresenter.ChestClosedPath), runner.CurrentChestSpriteForTests);

            var frames = new HashSet<PackOpenRevealRunner.ChestFrame>();
            var sprites = new HashSet<Sprite>();
            float deadline = Time.realtimeSinceStartup + 6f;
            while (runner.IsOpeningForTests && Time.realtimeSinceStartup < deadline)
            {
                frames.Add(runner.CurrentChestFrameForTests);
                sprites.Add(runner.CurrentChestSpriteForTests);
                Assert.AreEqual(0, runner.CountVisibleTilesForTests(), "cards stay hidden until the burst finishes");
                yield return null;
            }

            Assert.IsFalse(runner.IsOpeningForTests, "the opening must finish");
            CollectionAssert.IsSupersetOf(frames, new[] { PackOpenRevealRunner.ChestFrame.Opening, PackOpenRevealRunner.ChestFrame.Burst });
            Assert.IsTrue(sprites.Contains(Res(PackOpenOverlayPresenter.ChestOpeningPath)), "the packaged opening frame was shown");
            Assert.IsTrue(sprites.Contains(Res(PackOpenOverlayPresenter.ChestBurstPath)), "the packaged burst frame was shown");
            Assert.IsFalse(runner.ChestVisibleForTests, "the chest has faded out after the burst");

            // Sequential reveal: the visible-card count only ever grows by one at a time.
            int last = 0;
            deadline = Time.realtimeSinceStartup + 12f;
            while (!runner.IsCompleteForTests && Time.realtimeSinceStartup < deadline)
            {
                int now = runner.CountVisibleTilesForTests();
                Assert.LessOrEqual(now - last, 1, "cards reveal one at a time");
                last = Mathf.Max(last, now);
                yield return null;
            }

            Assert.IsTrue(runner.IsCompleteForTests, "the reveal must reach the final state");
            Assert.AreEqual(runner.TotalTilesForTests, runner.CountVisibleTilesForTests());
            Button cont = canvas.Find("PackOpenOverlay/PackOpenDim/ModalPanel/BtnContinue").GetComponent<Button>();
            Assert.IsTrue(cont.interactable, "Continue unlocks at the final state");
        }

        [UnityTest]
        public IEnumerator Skip_DuringTheOpening_JumpsToTheFinalState_AndNothingResumesLater()
        {
            ShopPresenter shop = OpenShop();
            Assert.IsTrue(shop.PurchaseForTests(CollectionPackCatalog.ScoutCacheSkuId));
            PackOpenRevealRunner runner = shop.PackRevealRunnerForTests;
            yield return null;
            Assert.IsTrue(runner.IsOpeningForTests);

            PackOpenOverlayPresenter.SkipButtonForTests(ShopCanvas()).onClick.Invoke();

            Assert.IsFalse(runner.IsOpeningForTests);
            Assert.IsTrue(runner.IsCompleteForTests);
            Assert.AreEqual(runner.TotalTilesForTests, runner.CountVisibleTilesForTests());
            Assert.IsFalse(runner.ChestVisibleForTests);

            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(runner.TotalTilesForTests, runner.CountVisibleTilesForTests(), "no stale coroutine re-hides or re-reveals anything");
            Assert.IsFalse(runner.ChestVisibleForTests, "the stopped opening must not bring the chest back");
        }

        [UnityTest]
        public IEnumerator ReducedMotion_SettlesInstantly_WithTheStaticMarkerBehindTheCards()
        {
            MotionPolicy.ReduceMotion = true;
            ShopPresenter shop = OpenShop();
            Assert.IsTrue(shop.PurchaseForTests(CollectionPackCatalog.ScoutCacheSkuId));
            PackOpenRevealRunner runner = shop.PackRevealRunnerForTests;

            Assert.IsFalse(runner.IsOpeningForTests);
            Assert.IsTrue(runner.IsCompleteForTests, "final state on the very first frame");
            Assert.AreEqual(runner.TotalTilesForTests, runner.CountVisibleTilesForTests());

            Transform chest = PackOpenOverlayPresenter.ChestForTests(ShopCanvas());
            Assert.IsNotNull(chest);
            Assert.AreSame(Res(PackOpenOverlayPresenter.ChestStaticPath), runner.CurrentChestSpriteForTests, "the packaged static frame");
            Assert.IsTrue(chest.gameObject.activeSelf && runner.ChestVisibleForTests, "the marker stays settled");
            Assert.IsFalse(chest.GetComponent<Image>().raycastTarget);
            Assert.Less(chest.GetSiblingIndex(), chest.parent.Find("DrawScroll").GetSiblingIndex(), "the marker sits behind the cards");

            yield return new WaitForSeconds(0.3f);
            Assert.IsEmpty(ShopCanvas().GetComponentsInChildren<Animator>(true));
            Assert.AreEqual(runner.TotalTilesForTests, runner.CountVisibleTilesForTests());
        }

        [UnityTest]
        public IEnumerator Teardown_MidOpening_LeavesNothingBehind_AndReopenNeverDuplicates()
        {
            ShopPresenter shop = OpenShop();
            Assert.IsTrue(shop.PurchaseForTests(CollectionPackCatalog.ScoutCacheSkuId));
            PackOpenRevealRunner first = shop.PackRevealRunnerForTests;
            yield return null;
            Assert.IsTrue(first.IsOpeningForTests);

            PackOpenOverlayPresenter.Dismiss(ShopCanvas());
            yield return null; // deferred Destroy lands
            yield return new WaitForSeconds(0.2f);

            Assert.IsTrue(first == null, "the reveal runner is destroyed with its overlay");
            Assert.AreEqual(0, LiveOverlayCount());
            Assert.IsNull(PackOpenOverlayPresenter.ChestForTests(ShopCanvas()));

            // Reopen twice in a row: still exactly one live overlay, and it plays its own opening.
            Assert.IsTrue(shop.PurchaseForTests(CollectionPackCatalog.SingleSigilSkuId));
            Assert.IsTrue(shop.PurchaseForTests(CollectionPackCatalog.ScoutCacheSkuId));
            Assert.AreEqual(1, LiveOverlayCount(), "no duplicate shell, even before deferred Destroy lands");
            yield return null;
            Assert.AreEqual(1, LiveOverlayCount());
            PackOpenRevealRunner second = shop.PackRevealRunnerForTests;
            Assert.IsNotNull(second);
            Assert.IsTrue(second.IsOpeningForTests, "the reopened overlay starts a fresh opening");
        }

        [UnityTest]
        public IEnumerator Phases_AdvanceInOrder_AndCardsStayHiddenThroughTheSettleBeat()
        {
            ShopPresenter shop = OpenShop();
            Assert.IsTrue(shop.PurchaseForTests(CollectionPackCatalog.ScoutCacheSkuId));
            PackOpenRevealRunner runner = shop.PackRevealRunnerForTests;
            Assert.AreEqual(PackOpenRevealRunner.PresentationPhase.Anticipation, runner.CurrentPhaseForTests);

            var order = new List<PackOpenRevealRunner.PresentationPhase>();
            float deadline = Time.realtimeSinceStartup + 6f;
            while (runner.IsOpeningForTests && Time.realtimeSinceStartup < deadline)
            {
                PackOpenRevealRunner.PresentationPhase p = runner.CurrentPhaseForTests;
                if (order.Count == 0 || order[order.Count - 1] != p) order.Add(p);
                Assert.AreEqual(0, runner.CountVisibleTilesForTests(), "no card before the settle beat ends");
                yield return null;
            }

            Assert.AreEqual(PackOpenRevealRunner.PresentationPhase.Anticipation, order[0]);
            for (int i = 1; i < order.Count; i++) Assert.Greater((int)order[i], (int)order[i - 1], "phases never go backwards");
            Assert.IsTrue(order.Contains(PackOpenRevealRunner.PresentationPhase.Burst));
            Assert.IsFalse(runner.ChestVisibleForTests);
        }

        [UnityTest]
        public IEnumerator Skip_AtEveryPhase_SettlesOnce_AndLeavesNoChestOrStaleCoroutine()
        {
            foreach (PackOpenRevealRunner.PresentationPhase target in new[]
            {
                PackOpenRevealRunner.PresentationPhase.Anticipation, PackOpenRevealRunner.PresentationPhase.Opening,
                PackOpenRevealRunner.PresentationPhase.Burst, PackOpenRevealRunner.PresentationPhase.Settle
            })
            {
                ShopPresenter shop = OpenShop();
                Assert.IsTrue(shop.PurchaseForTests(CollectionPackCatalog.ScoutCacheSkuId));
                PackOpenRevealRunner runner = shop.PackRevealRunnerForTests;

                float deadline = Time.realtimeSinceStartup + 6f;
                while (runner.CurrentPhaseForTests != target && runner.IsOpeningForTests && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.AreEqual(target, runner.CurrentPhaseForTests, "reached the phase under test");

                PackOpenOverlayPresenter.SkipButtonForTests(ShopCanvas()).onClick.Invoke();
                Assert.AreEqual(PackOpenRevealRunner.PresentationPhase.Done, runner.CurrentPhaseForTests);
                Assert.IsTrue(runner.IsCompleteForTests);
                Assert.AreEqual(runner.TotalTilesForTests, runner.CountVisibleTilesForTests());
                Assert.IsFalse(runner.ChestVisibleForTests);

                yield return new WaitForSeconds(0.3f);
                Assert.AreEqual(runner.TotalTilesForTests, runner.CountVisibleTilesForTests(), "nothing resumes after Skip");
                Assert.IsFalse(runner.ChestVisibleForTests);
                Assert.AreEqual(PackOpenRevealRunner.PresentationPhase.Done, runner.CurrentPhaseForTests);

                PackOpenOverlayPresenter.Dismiss(ShopCanvas());
                yield return null;
                yield return null;
                Assert.AreEqual(0, LiveOverlayCount(), "replay cleanup: no overlay left after dismissal");
            }
        }

        [UnityTest]
        public IEnumerator Replay_AfterSkip_StartsAFreshAnticipation_WithOneOverlay()
        {
            ShopPresenter shop = OpenShop();
            Assert.IsTrue(shop.PurchaseForTests(CollectionPackCatalog.ScoutCacheSkuId));
            yield return null;
            PackOpenOverlayPresenter.SkipButtonForTests(ShopCanvas()).onClick.Invoke();
            Assert.IsTrue(shop.PurchaseForTests(CollectionPackCatalog.SingleSigilSkuId));
            Assert.AreEqual(1, LiveOverlayCount());
            yield return null;
            PackOpenRevealRunner again = shop.PackRevealRunnerForTests;
            Assert.IsTrue(again.IsOpeningForTests);
            Assert.AreEqual(PackOpenRevealRunner.PresentationPhase.Anticipation, again.CurrentPhaseForTests);
            Assert.AreEqual(0, again.CountVisibleTilesForTests());
            Assert.IsTrue(again.ChestVisibleForTests);
            Assert.AreEqual(1, LiveOverlayCount());
        }

        [UnityTest]
        public IEnumerator ReducedMotion_HasNoPhases_NoCoroutine_AndStaysDone()
        {
            MotionPolicy.ReduceMotion = true;
            ShopPresenter shop = OpenShop();
            Assert.IsTrue(shop.PurchaseForTests(CollectionPackCatalog.ScoutCacheSkuId));
            PackOpenRevealRunner runner = shop.PackRevealRunnerForTests;
            Assert.AreEqual(PackOpenRevealRunner.PresentationPhase.Done, runner.CurrentPhaseForTests);
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(PackOpenRevealRunner.PresentationPhase.Done, runner.CurrentPhaseForTests);
            Assert.IsTrue(runner.IsCompleteForTests);
        }

        [UnityTest]
        public IEnumerator OverlayDecoration_NeverInterceptsInput_WhileTheOpeningPlays()
        {
            ShopPresenter shop = OpenShop();
            Assert.IsTrue(shop.PurchaseForTests(CollectionPackCatalog.ScoutCacheSkuId));
            Transform chest = PackOpenOverlayPresenter.ChestForTests(ShopCanvas());
            yield return null;
            Assert.IsFalse(chest.GetComponent<Image>().raycastTarget);
            Assert.IsFalse(chest.GetComponent<CanvasGroup>().blocksRaycasts, "even mid-animation the chest never blocks a tap");
            Assert.IsTrue(PackOpenOverlayPresenter.SkipButtonForTests(ShopCanvas()).interactable, "Skip stays tappable during the opening");
        }
    }
}
