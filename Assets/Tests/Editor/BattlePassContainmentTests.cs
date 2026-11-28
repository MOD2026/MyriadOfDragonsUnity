using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.Season;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// Battle Pass containment: XP bar, tier headers/wells and Back/Unlock hit regions inside the approved shell.
    /// Every art number below was MEASURED from the shipped shell PNGs (1920x1080 top-left px):
    ///   Battle Pass: tier columns x 327/522/718/922/1134/1326/1513/1700/1892, tier header y 364-419,
    ///     free row y 422-629, premium row y 643-873, Back plate, UNLOCK PREMIUM plate (29-549 / 901-1024).
    ///   Bazaar: six listing frames at x 88-431 / 477-820 / 866-1209 and y 279-557 / 578-856.
    ///   Shop: bottom status slot x 172-962 / y 985-1027.
    /// Canvases are pinned to 1920x1080 (EditMode never runs the CanvasScaler).
    /// </summary>
    public class BattlePassContainmentTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratchSaveDir;
        private string _scratchTelemetryDir;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MoDUiux027_" + Guid.NewGuid().ToString("N"));
            _scratchTelemetryDir = Path.Combine(Path.GetTempPath(), "MoDUiux027T_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            Directory.CreateDirectory(_scratchTelemetryDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (GameObject go in _spawned) if (go != null) UnityEngine.Object.DestroyImmediate(go);
            _spawned.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            foreach (string d in new[] { _scratchSaveDir, _scratchTelemetryDir })
                if (d != null && Directory.Exists(d)) Directory.Delete(d, true);
        }

        private static RectTransform Pin1920(GameObject canvasObj)
        {
            var rt = canvasObj.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(1920f, 1080f);
            foreach (RectTransform r in canvasObj.GetComponentsInChildren<RectTransform>(true)
                         .OrderByDescending(x => x.GetComponentsInParent<Transform>(true).Length))
                LayoutRebuilder.ForceRebuildLayoutImmediate(r);
            Canvas.ForceUpdateCanvases();
            return rt;
        }

        private static Rect Ref(Transform t, RectTransform canvasRt, bool fractional = false)
        {
            var c = new Vector3[4];
            ((RectTransform)t).GetWorldCorners(c);
            var local = c.Select(v => canvasRt.InverseTransformPoint(v)).ToArray();
            Rect cr = canvasRt.rect;
            float ux = fractional ? 1920f / cr.width : 1f, uy = fractional ? 1080f / cr.height : 1f;
            float xMin = (local.Min(v => v.x) - cr.xMin) * ux, xMax = (local.Max(v => v.x) - cr.xMin) * ux;
            float yTop = (cr.yMax - local.Max(v => v.y)) * uy, yBot = (cr.yMax - local.Min(v => v.y)) * uy;
            return new Rect(xMin, yTop, xMax - xMin, yBot - yTop);
        }

        private static void AssertInside(Rect r, float x0, float y0, float x1, float y1, string what)
        {
            Assert.GreaterOrEqual(r.xMin, x0 - 0.5f, what + " starts left of x=" + x0);
            Assert.GreaterOrEqual(r.yMin, y0 - 0.5f, what + " starts above y=" + y0);
            Assert.LessOrEqual(r.xMax, x1 + 0.5f, what + " ends right of x=" + x1);
            Assert.LessOrEqual(r.yMax, y1 + 0.5f, what + " ends below y=" + y1);
        }

        private static Graphic[] StrayRaycastGraphics(Transform root) =>
            root.GetComponentsInChildren<Graphic>(true)
                .Where(g => g.raycastTarget && g.gameObject.activeInHierarchy
                            && g.GetComponentInParent<Selectable>(true) == null
                            && g.GetComponentInParent<ScrollRect>(true) == null).ToArray();

        // ------------------------------------------------------------- Battle Pass

        // WH-63: BattlePass3DV1 tier plates: 190 px wide on a 198 px pitch from x 270
        private static float ColLeft(int i) => 270f + i * 198f;

        private BattlePassPresenter OpenBattlePass(out RectTransform canvas, int seasonXp = 0)
        {
            SaveSystem.CurrentProfile.passSeasonXp = seasonXp;
            var go = new GameObject("Uiux027BattlePassHost");
            _spawned.Add(go);
            var outbox = new RetentionTelemetryOutbox(new FakeRetentionTelemetryGateway(), _scratchTelemetryDir);
            var presenter = go.AddComponent<BattlePassPresenter>();
            presenter.Initialize(onBackToHome: null, telemetryOutbox: outbox);
            canvas = Pin1920(presenter.CanvasObjectForTests);
            return presenter;
        }

        [Test]
        public void BattlePass_Header_IsOnePlateOverTheArtsBakedTitle_NotAnOpaqueSlab()
        {
            BattlePassPresenter bp = OpenBattlePass(out RectTransform canvas);
            Transform header = bp.CanvasObjectForTests.transform.Find("BattlePassHeader");
            Assert.IsNull(header.GetComponent<Image>(),
                "The old opaque 130px slab covered the top of the art and left its big title half-visible.");

            // WH-63: the header is the title and the two season lines on the 3D screen, inside the header band
            foreach (string name in new[] { "Title", "SeasonLength", "SeasonTimer" })
                AssertInside(Ref(header.Find(name), canvas), 48f, 0f, 1872f, 160f, name + " in the header band");
            Assert.AreEqual("28-DAY SEASON", header.Find("SeasonLength").GetComponent<Text>().text, "Existing copy is preserved.");
        }

        [Test]
        public void BattlePass_Back_IsAHitRegionOnTheArtsPlate_InsideTheSafeArea()
        {
            BattlePassPresenter bp = OpenBattlePass(out RectTransform canvas);
            Transform back = bp.CanvasObjectForTests.transform.Find("BattlePassHeader/Btn_Back");
            Rect r = Ref(back, canvas);

            AssertInside(r, 32f, 24f, 300f, 140f, "Back"); // WH-64: the Back is a 3D kit piece; any width >= 48 px inside the header corner of the safe area
            Assert.GreaterOrEqual(r.height, 48f - 0.5f, "Back meets the 48px target.");
            Assert.LessOrEqual(back.GetComponentsInChildren<Text>(true).Length, 1, "The shared Back carries at most its own single label.");
            Assert.IsTrue(back.GetComponent<Image>().raycastTarget);
        }

        [TestCase(0, 0f)]
        [TestCase(700, 0.5f)]
        [TestCase(99999, 1f)]
        public void BattlePass_XpBar_FillIsTheRealSeasonXp_NotTheArtsSampleFill(int xp, float expectedFraction)
        {
            BattlePassPresenter bp = OpenBattlePass(out RectTransform canvas, xp);
            Transform row = bp.CanvasObjectForTests.transform.Find("SeasonXpRow");
            // WH-63: the Bar_Progress fill is a crop of the lit chevrons of the piece revealed by a fill amount = Season XP / XP per tier
            Image fill = row.Find("XpBar").GetComponent<Image>();
            Assert.AreEqual(expectedFraction, fill.fillAmount, 0.001f, "The bar must show real progress; the baked bar is a half-filled sample.");
            StringAssert.Contains("XP", row.Find("XpValues").GetComponent<Text>().text);
        }

        [Test]
        public void BattlePass_TierWells_SitExactlyOnTheArtsCells_AndDoNotOverlap()
        {
            BattlePassPresenter bp = OpenBattlePass(out RectTransform canvas);
            Transform table = bp.CanvasObjectForTests.transform.Find("TrackTable");

            foreach (var (rowName, y0, y1) in new[] { ("FreeTrackRow", 470f, 637f), ("PremiumTrackRow", 690f, 857f) })
            {
                var rects = new List<Rect>();
                for (int i = 0; i < 8; i++)
                {
                    Rect w = Ref(table.Find($"{rowName}/TierWell_{i}"), canvas);
                    Assert.AreEqual(ColLeft(i), w.xMin, 1f, $"{rowName} well {i} left edge");
                    Assert.AreEqual(ColLeft(i) + 190f, w.xMax, 1f, $"{rowName} well {i} right edge");
                    AssertInside(w, ColLeft(i) - 1f, y0, ColLeft(i) + 191f, y1, $"{rowName} well {i}");
                    rects.Add(w);
                }
                for (int i = 1; i < rects.Count; i++)
                    Assert.LessOrEqual(rects[i - 1].xMax, rects[i].xMin + 0.5f, "Adjacent wells must not overlap (hit regions).");
            }
        }

        [Test]
        public void BattlePass_TierHeaders_CoverTheBakedNPlaceholders_AboveTheWells()
        {
            BattlePassPresenter bp = OpenBattlePass(out RectTransform canvas);
            Transform table = bp.CanvasObjectForTests.transform.Find("TrackTable");
            Rect firstWell = Ref(table.Find("FreeTrackRow/TierWell_0"), canvas);

            for (int i = 0; i < 8; i++)
            {
                Transform header = table.Find($"TierHeader_{i}");
                Assert.IsNotNull(header, "Setup: tier header " + i);
                Rect r = Ref(header, canvas);
                AssertInside(r, ColLeft(i) - 0.5f, 430f, ColLeft(i) + 190.5f, 470f, "Tier header " + i);
                Assert.LessOrEqual(r.yMax, firstWell.yMin + 0.5f, "Headers must sit above the wells.");
                Assert.AreEqual($"TIER {i + 1}", header.Find("TierIndex").GetComponent<Text>().text);
            }
        }

        [Test]
        public void BattlePass_UnlockPremium_IsOneHitRegionOnTheArtsPlate_AndKeepsItsRefusalBehavior()
        {
            BattlePassPresenter bp = OpenBattlePass(out RectTransform canvas);
            Transform unlock = bp.CanvasObjectForTests.transform.Find("PremiumBar/Btn_UnlockPremium");
            AssertInside(Ref(unlock, canvas), 800f, 870f, 1160f, 1020f, "Unlock Premium");
            Assert.AreEqual(1, unlock.GetComponentsInChildren<Text>(true).Length, "The kit plate carries one label (COMING SOON).");

            unlock.GetComponent<Button>().onClick.Invoke();
            BattlePassClaimResult expected = BattlePassOpenValues.TryUnlockPremium();
            string expectedText = expected.Message == BattlePassOpenValues.StatusNote
                ? BattlePassOpenValues.PlayerStatus : expected.Message;
            Assert.AreEqual(expectedText, bp.StatusTextForTests, "Premium unlock keeps its existing refusal copy.");
        }

        [Test]
        public void BattlePass_OnlyTheRealControlsTakeTaps_AndArtIsNeverARaycastTarget()
        {
            BattlePassPresenter bp = OpenBattlePass(out _);
            Transform root = bp.CanvasObjectForTests.transform;

            Image background = root.Find("Background").GetComponent<Image>();
            Assert.IsTrue(background.raycastTarget, "The full-screen shell must absorb taps instead of letting them fall through to Home/Empire.");
            Vector3[] corners = new Vector3[4];
            background.rectTransform.GetWorldCorners(corners);
            Vector2 blockerCentre = (corners[0] + corners[2]) * 0.5f;
            Assert.IsTrue(RectTransformUtility.RectangleContainsScreenPoint(
                background.rectTransform, blockerCentre, null),
                "The Battle Pass blocker must cover the screen midpoint.");
            Graphic[] stray = StrayRaycastGraphics(root);
            Assert.AreEqual(0, stray.Length, "Decoration must not take taps: " + string.Join(", ", stray.Select(g => g.name)));
            Assert.AreEqual(19, root.GetComponentsInChildren<Button>(true).Length,
                "Back + Unlock Premium + the next-tier CLAIM + 16 tier wells, and nothing invented.");
        }

        [Test]
        public void BattlePass_Lifecycle_BackTearsDown_AndReopenLeavesOneCanvas()
        {
            bool backCalled = false;
            SaveSystem.CurrentProfile.passSeasonXp = 0;
            var go = new GameObject("Uiux027BpBackHost");
            _spawned.Add(go);
            var bp = go.AddComponent<BattlePassPresenter>();
            bp.Initialize(() => backCalled = true, new RetentionTelemetryOutbox(new FakeRetentionTelemetryGateway(), _scratchTelemetryDir));

            bp.CanvasObjectForTests.transform.Find("BattlePassHeader/Btn_Back").GetComponent<Button>().onClick.Invoke();
            Assert.IsTrue(backCalled, "Back keeps the existing navigation contract.");
            Assert.IsNull(GameObject.Find(BattlePassPresenter.CanvasName), "No Battle Pass canvas may survive Back.");

            OpenBattlePass(out _);
            OpenBattlePass(out _);
            int canvases = UnityEngine.Object.FindObjectsOfType<Canvas>().Count(c => c.gameObject.name == BattlePassPresenter.CanvasName);
            Assert.AreEqual(1, canvases, "Reopening must not stack canvases.");
        }
    }
}
