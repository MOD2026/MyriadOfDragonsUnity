using System.IO;
using System.Linq;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>Final approved metagame corrections: Startup keeps all runtime content inside the safe area with no duplicate logo or
    /// provider icons; Daily Login draws no baked "[runtime]" or paused text in its normal state, keeps 56 px hit regions and has
    /// identical geometry under Reduced Motion.</summary>
    public class FinalMetagameCorrectionTests
    {
        private GameObject _host;
        private string _dir;
        private bool _savedReduce;

        [SetUp]
        public void SetUp()
        {
            // MT-87: the Social drawer shows Chat and Friends only where their gates are on and the player has answered the age screen.
            MyriadOfDragons.Metagame.ReleaseFlags.SetSnapshotForTests(MyriadOfDragons.Metagame.ReleaseFlags.Defaults(true));
            MyriadOfDragons.UI.AgeGate.TryAnswer(1, 1990, new System.DateTime(2026, 10, 21, 0, 0, 0, System.DateTimeKind.Utc));
            _savedReduce = MotionPolicy.ReduceMotion;
            _dir = Path.Combine(Path.GetTempPath(), "MoDFinalCorr_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            MyriadOfDragons.Metagame.ReleaseFlags.SetSnapshotForTests(null);
            MyriadOfDragons.UI.AgeGate.ClearForTests();
            MotionPolicy.ReduceMotion = _savedReduce;
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            if (_host != null) Object.DestroyImmediate(_host);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        /// <summary>Rect in 1920x1080 top-left pixels, walking the anchor chain up to the canvas.</summary>
        private static Rect Px(RectTransform target)
        {
            var chain = new System.Collections.Generic.List<RectTransform>();
            for (Transform t = target; t != null && t.GetComponent<Canvas>() == null; t = t.parent) chain.Add((RectTransform)t);
            chain.Reverse();
            float x0 = 0f, y0 = 0f, w = 1920f, h = 1080f;
            foreach (RectTransform r in chain)
            {
                if (Mathf.Approximately(r.anchorMin.x, r.anchorMax.x) && Mathf.Approximately(r.anchorMin.y, r.anchorMax.y))
                {
                    float ax = x0 + r.anchorMin.x * w, ay = y0 + (1f - r.anchorMin.y) * h;
                    float rx = ax + r.anchoredPosition.x - r.pivot.x * r.sizeDelta.x;
                    float ry = ay - r.anchoredPosition.y - (1f - r.pivot.y) * r.sizeDelta.y;
                    x0 = rx; y0 = ry; w = r.sizeDelta.x; h = r.sizeDelta.y;
                }
                else
                {
                    float nx0 = x0 + r.anchorMin.x * w + r.offsetMin.x, nx1 = x0 + r.anchorMax.x * w + r.offsetMax.x;
                    float ny0 = y0 + (1f - r.anchorMax.y) * h - r.offsetMax.y, ny1 = y0 + (1f - r.anchorMin.y) * h - r.offsetMin.y;
                    x0 = nx0; y0 = ny0; w = nx1 - nx0; h = ny1 - ny0;
                }
            }
            return new Rect(x0, y0, w, h);
        }

        private Transform OpenStartup()
        {
            _host = new GameObject("StartupFinalHost");
            StartupSoftLandingPresenter.SealPage = false;      // this test pins the castle key-art landing layout (Title / Subtitle); the seal page is the shipped default
            StartupSoftLandingPresenter p;
            try { p = _host.AddComponent<StartupSoftLandingPresenter>(); p.Initialize(); }
            finally { StartupSoftLandingPresenter.SealPage = true; }
            return p.CanvasObjectForTests.transform;
        }

        private Transform OpenDaily()
        {
            _host = new GameObject("DailyFinalHost");
            var p = _host.AddComponent<DailyLoginQuestsPresenter>();
            p.Initialize(onBackToHome: null);
            return p.CanvasObjectForTests.transform;
        }

        [Test]
        public void Startup_RuntimeContentStaysInsideTheSafeArea_WithNoLogoOrProviderIcons()
        {
            Transform canvas = OpenStartup();
            var safe = new Rect(48f, 32f, 1824f, 1016f);
            foreach (string path in new[] { "Title", "Subtitle", "Btn_Continue" })
            {
                Rect r = Px((RectTransform)canvas.Find(path));
                Assert.GreaterOrEqual(r.xMin, safe.xMin - 0.5f, path); Assert.LessOrEqual(r.xMax, safe.xMax + 0.5f, path);
                Assert.GreaterOrEqual(r.yMin, safe.yMin - 0.5f, path); Assert.LessOrEqual(r.yMax, safe.yMax + 0.5f, path);
            }
            // Only the backdrop, its atmosphere overlay and the single Continue plate carry sprites: no logo, no provider icons.
            var sprites = canvas.GetComponentsInChildren<Image>(true).Where(i => i.sprite != null).Select(i => i.name).ToList();
            CollectionAssert.AreEquivalent(new[] { "Background", "RuntimeAtmosphere", "Btn_Continue" }, sprites);
            Assert.AreEqual(1, canvas.GetComponentsInChildren<Button>(true).Length, "One entry action.");
        }

        [Test]
        public void DailyLogin_DrawsNoBakedRuntimeOrPausedText_InTheNormalState()
        {
            Transform canvas = OpenDaily();
            foreach (Text t in canvas.GetComponentsInChildren<Text>(false))
            {
                if (!t.enabled) continue;
                Assert.IsFalse(t.text.Contains("[runtime]") || t.text.Contains("[") && t.text.Contains("]"), t.name + ": " + t.text);
                StringAssert.DoesNotContain("PAUSED", t.text.ToUpperInvariant(), t.name + " must not show the paused state when the streak is live.");
            }
            Assert.IsNotEmpty(_host.GetComponent<DailyLoginQuestsPresenter>().StatusTextForTests, "Runtime streak copy is preserved.");
        }

        [Test]
        public void DailyLogin_EveryActionKeepsA56pxHitRegion_AndReducedMotionGeometryIsStatic()
        {
            MotionPolicy.ReduceMotion = false;
            Transform canvas = OpenDaily();
            var motion = canvas.GetComponentsInChildren<Button>(true).Where(b => b.interactable && b.targetGraphic != null && b.targetGraphic.raycastTarget)
                .ToDictionary(b => PathOf(b.transform, canvas), b => Px((RectTransform)b.transform));
            Assert.IsNotEmpty(motion);
            foreach (var kv in motion)
            {
                Assert.GreaterOrEqual(kv.Value.height, 56f - 0.5f, kv.Key + " height");
                Assert.GreaterOrEqual(kv.Value.width, 56f - 0.5f, kv.Key + " width");
            }

            Object.DestroyImmediate(_host);
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            MotionPolicy.ReduceMotion = true;
            Transform still = OpenDaily();
            foreach (var kv in motion)
            {
                Transform t = still.Find(kv.Key);
                Assert.IsNotNull(t, kv.Key);
                Rect r = Px((RectTransform)t);
                Assert.AreEqual(kv.Value.x, r.x, 0.5f, kv.Key); Assert.AreEqual(kv.Value.y, r.y, 0.5f, kv.Key);
                Assert.AreEqual(kv.Value.width, r.width, 0.5f, kv.Key); Assert.AreEqual(kv.Value.height, r.height, 0.5f, kv.Key);
            }
        }

        [Test]
        public void Social_KeepsOneRail_OneShellPerTab_AndOneComposer()
        {
            _host = new GameObject("SocialFinalHost");
            var home = _host.AddComponent<HomePagePresenter>();
            home.BuildHomePageUIForTests();
            home.OpenSocialDrawerForTests();
            Transform drawer = home.SocialDrawerObjectForTests.transform;
            CollectionAssert.AreEquivalent(new[] { "Dest_CHAT", "Dest_MAIL", "Dest_FRIENDS" },
                drawer.GetComponentsInChildren<Button>(true).Where(b => b.name.StartsWith("Dest_")).Select(b => b.name).ToList(),
                "One Chat/Mail/Friends rail, owned by the drawer.");

            string[] canvases = { ChatSocialPresenter.CanvasName, "MailInboxCanvas", "FriendsCanvas" };
            string[] tabs = { "Dest_CHAT", "Dest_MAIL", "Dest_FRIENDS" };
            for (int i = 0; i < tabs.Length; i++)
            {
                drawer.Find("TabBar/" + tabs[i]).GetComponent<Button>().onClick.Invoke();
                Canvas live = Object.FindObjectsOfType<Canvas>().Single(c => c != null && c.gameObject.activeInHierarchy && c.gameObject.name == canvases[i]);
                Assert.AreEqual(0, live.GetComponentsInChildren<Button>(true).Count(b => b.name.StartsWith("Dest_")), canvases[i] + " draws no second rail.");
                Assert.AreEqual(1, live.GetComponentsInChildren<Image>(true).Count(im => im.sprite != null && im.sprite.name.StartsWith("social_board_guild_shell")),
                    canvases[i] + " draws the shared shell exactly once.");
                int composers = live.GetComponentsInChildren<InputField>(true).Length;
                Assert.AreEqual(i == 0 ? 1 : 0, composers, canvases[i] + " composer count");
            }
        }

        private static string PathOf(Transform t, Transform root)
        {
            string p = t.name;
            for (Transform q = t.parent; q != null && q != root; q = q.parent) p = q.name + "/" + p;
            return p;
        }
    }
}
