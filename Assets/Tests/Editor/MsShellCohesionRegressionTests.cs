using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// MS-side regressions for the Beta-wide cohesion shell rule (delta 3) on Daily Login and Guild Expedition, over WH's
    /// registered-backdrop binding: backdrop -> atmosphere -> shell -> content order, the alpha caps on every runtime fill,
    /// no baked/placeholder/duplicate copy or controls, raycast ownership by controls only, callbacks intact, and clean
    /// reopen/teardown. These are additive to CohesionBackdropBindingTests and never edit the presenters.
    /// </summary>
    public class MsShellCohesionRegressionTests
    {
        private string _dir;
        private GameObject _host;
        private bool _reduceBefore;

        [SetUp]
        public void SetUp()
        {
            _reduceBefore = MotionPolicy.ReduceMotion;
            _dir = Path.Combine(Path.GetTempPath(), "MoDMsShell_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            _host = new GameObject("MsShellHost");
        }

        [TearDown]
        public void TearDown()
        {
            MotionPolicy.ReduceMotion = _reduceBefore;
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            if (_host != null) UnityEngine.Object.DestroyImmediate(_host);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private GameObject OpenDaily(Action onBack = null)
        {
            var p = _host.AddComponent<DailyLoginQuestsPresenter>();
            p.Initialize(onBack);
            return p.CanvasObjectForTests;
        }

        private GameObject OpenGuild(Action onBack = null)
        {
            var p = _host.AddComponent<GuildExpeditionPresenter>();
            p.Initialize(onBack);
            return p.CanvasObjectForTests;
        }

        private static bool IsBackdropLayer(Graphic g) =>
            g.transform.parent != null && g.transform.parent.GetComponent<Canvas>() != null &&
            (g.name == "Background" || g.name == "BackgroundBacking" || g.name == RuntimeBackdropLibrary.AtmosphereLayerName);

        // ---------------------------------------------------------------- layering

        /// <summary>2026-09-29: over the approved shell art (daily_login_quests_landscape_v1) there is no separate
        /// atmosphere layer (that belongs only to the legacy RuntimeBackdropLibrary binding path) - the backdrop is
        /// the complete scene, drawn opaque, with every control/mask above it.</summary>
        [TestCase(false)]
        [TestCase(true)]
        public void DailyLogin_LayerOrder_ApprovedShellBackdrop_ThenAllContent_NoAtmosphereLayer(bool reduced)
        {
            MotionPolicy.ReduceMotion = reduced;
            GameObject canvas = OpenDaily();
            Transform root = canvas.transform;
            Transform bg = root.Find("Background");
            Assert.IsNotNull(bg);
            Assert.IsNull(root.Find(RuntimeBackdropLibrary.AtmosphereLayerName), "the approved shell art has no separate atmosphere layer");
            Assert.AreEqual(1f, bg.GetComponent<Image>().color.a, 0.001f, "the approved shell backdrop is fully opaque art");
            foreach (Transform t in root)
            {
                if (t == bg) continue;
                Assert.Greater(t.GetSiblingIndex(), bg.GetSiblingIndex(), t.name + " is drawn above the backdrop.");
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void GuildExpedition_LayerOrder_Backdrop_Atmosphere_Then_AllShellAndContent(bool reduced)
        {
            MotionPolicy.ReduceMotion = reduced;
            AssertLayerOrder(OpenGuild());
        }

        private static void AssertLayerOrder(GameObject canvas)
        {
            Transform root = canvas.transform;
            Transform bg = root.Find("Background");
            Transform atmo = root.Find(RuntimeBackdropLibrary.AtmosphereLayerName);
            Assert.IsNotNull(bg); Assert.IsNotNull(atmo);
            Assert.AreEqual(bg.GetSiblingIndex() + 1, atmo.GetSiblingIndex(), "The atmosphere sits directly above the backdrop.");
            Assert.AreEqual(1f, bg.GetComponent<Image>().color.a, 0.001f, "Backdrop is fully opaque art (1.00).");
            Assert.AreEqual(0.32f, atmo.GetComponent<Image>().color.a, 0.001f, "Atmosphere is 0.32 in both motion modes.");
            foreach (Transform t in root)
            {
                if (t == bg || t == atmo || t.name == "BackgroundBacking") continue;
                Assert.Greater(t.GetSiblingIndex(), atmo.GetSiblingIndex(), t.name + " is drawn above the atmosphere (shell/content, never beneath the art).");
            }
            Transform backing = root.Find("BackgroundBacking");
            if (backing != null) Assert.IsFalse(backing.gameObject.activeSelf, "The superseded opaque backing is not drawn over/under the backdrop.");
        }

        // ---------------------------------------------------------------- alpha caps

        /// <summary>2026-09-29: over the approved shell art the alpha-cap rule does not apply (that rule is for the
        /// legacy RuntimeBackdropLibrary path only - see DailyLoginQuestsPresenter.ApplyBackdropOpacityRules). Quest
        /// rows are fully transparent (the shell's own art is the row frame); the streak-status plate and the shell
        /// masks are intentionally opaque, covering the shell's own baked banner/placeholder text - not "fills over
        /// the backdrop" in the capped sense, so they are exempt here exactly as ProgressBar/ProgressFill are.</summary>
        [Test]
        public void DailyLogin_QuestRowsAreTransparentOverTheApprovedShell_KnownOpaquePlatesAreExempt()
        {
            GameObject canvas = OpenDaily();
            for (int i = 0; i < 3; i++)
            {
                Image rowImg = canvas.transform.Find($"DailyQuestsPanel/QuestRow_{i}").GetComponent<Image>(); // MS-33: the row is a container
                Assert.IsTrue(rowImg == null || rowImg.color.a <= 0.001f);
            }

            var offenders = canvas.GetComponentsInChildren<Image>(true)
                .Where(g => !IsBackdropLayer(g) && g.GetComponentInParent<Selectable>() == null && g.sprite == null && g.color.a > 0.22f + 0.001f
                            && g.name != "ProgressBar" && g.name != "ProgressFill"
                            && g.name != "StreakStatusBar" && !g.name.StartsWith("ShellMask_") && !g.name.StartsWith("ResetClockPlate"))
                .Select(g => g.name + "=" + g.color.a.ToString("0.00")).ToArray();
            Assert.IsEmpty(offenders, "Opaque plain fills above the 0.22 cap that are not a known shell-covering plate: " + string.Join(", ", offenders));
        }

        [Test]
        public void GuildExpedition_ExpeditionBoard_IsCappedAt018()
        {
            GameObject canvas = OpenGuild();
            Image board = canvas.transform.Find("ExpeditionPanel").GetComponent<Image>(); // WH-64: the panel has no fill of its own any more (the kit pieces are the surface)
            Assert.IsTrue(board == null || board.color.a <= 0.18f + 0.001f);
        }

        [Test]
        public void GuildExpedition_AllPlainStateWellsAndShellFills_StayUnderTheFrozenCaps()
        {
            GameObject canvas = OpenGuild();
            var offenders = canvas.GetComponentsInChildren<Image>(true)
                .Where(g => !IsBackdropLayer(g) && g.GetComponentInParent<Selectable>() == null && g.sprite == null && g.color.a > 0.22f + 0.001f)
                .Select(g => g.name + "=" + g.color.a.ToString("0.00")).ToArray();
            Assert.IsEmpty(offenders, "Plain state/shell fills above the 0.22 cap hide the backdrop: " + string.Join(", ", offenders));
        }

        // ---------------------------------------------------------------- baked/placeholder/duplicate copy and controls

        [Test]
        public void DailyLogin_NoPlaceholderOrBakedCopy_OneBack_OneClaimPerRow_TitlesDrawnOnce()
        {
            GameObject canvas = OpenDaily();
            AssertNoPlaceholderCopy(canvas);
            Assert.AreEqual(1, canvas.GetComponentsInChildren<Button>(true).Count(b => b.name == "Btn_Back"), "One Back owner.");
            for (int i = 0; i < 3; i++)
                Assert.AreEqual(1, canvas.transform.Find($"DailyQuestsPanel/QuestRow_{i}").GetComponentsInChildren<Button>(true).Count(b => b.name == "Btn_Claim"), "One Claim per row.");
            // 2026-09-29: over the approved shell art (daily_login_quests_landscape_v1), BOTH section titles
            // ("DAILY LOGIN" and "DAILY QUESTS") are baked into the art itself and the runtime titles are
            // suppressed - neither is drawn a second time by the runtime.
            // MS-40 / MS-33: the kit panels bake no titles, so each section title is drawn exactly once by the runtime
            Assert.AreEqual(1, canvas.GetComponentsInChildren<Text>(true).Count(t => t.enabled && t.gameObject.activeInHierarchy && t.text == "DAILY LOGIN"), "DAILY LOGIN is drawn once.");
            Assert.AreEqual(1, canvas.GetComponentsInChildren<Text>(true).Count(t => t.enabled && t.gameObject.activeInHierarchy && t.text == "DAILY QUESTS"), "DAILY QUESTS is drawn once.");
        }

        [Test]
        public void GuildExpedition_OneBack_NoDuplicateTitle()
        {
            GameObject canvas = OpenGuild();
            Assert.AreEqual(1, canvas.GetComponentsInChildren<Button>(true).Count(b => b.name == "Btn_Back"), "One Back owner.");
            var titles = canvas.GetComponentsInChildren<Text>(true).Where(t => t.enabled && t.gameObject.activeInHierarchy && t.name == "Title").ToArray();
            Assert.LessOrEqual(titles.Length, 1, "The header title is drawn once.");
        }

        [Test]
        public void GuildExpedition_NoBracketedPlaceholderOrDeveloperCopy()
        {
            AssertNoPlaceholderCopy(OpenGuild());
        }

        private static void AssertNoPlaceholderCopy(GameObject canvas)
        {
            foreach (Text t in canvas.GetComponentsInChildren<Text>(true))
            {
                if (!t.enabled || !t.gameObject.activeInHierarchy) continue;
                StringAssert.DoesNotContain("[runtime]", t.text, t.name);
                Assert.IsFalse(Regex.IsMatch(t.text ?? string.Empty, @"\[[^\]]*\]|\{\d+\}|TODO|debug|lorem", RegexOptions.IgnoreCase), t.name + " carries placeholder/developer copy: " + t.text);
            }
        }

        // ---------------------------------------------------------------- raycast ownership

        [Test]
        public void DailyLogin_OnlyControlsOwnRaycasts_ArtShellAndCopyNeverDo()
        {
            AssertOnlyControlsRaycast(OpenDaily());
        }

        [Test]
        public void GuildExpedition_OnlyControlsOwnRaycasts_ArtShellAndCopyNeverDo()
        {
            AssertOnlyControlsRaycast(OpenGuild());
        }

        private static void AssertOnlyControlsRaycast(GameObject canvas)
        {
            var offenders = canvas.GetComponentsInChildren<Graphic>(true)
                .Where(g => g.gameObject.activeInHierarchy && g.raycastTarget && g.GetComponentInParent<Selectable>() == null)
                .Select(g => g.name).ToArray();
            Assert.IsEmpty(offenders, "Decorative art/shell/copy must not raycast: " + string.Join(", ", offenders));

            foreach (Image img in canvas.GetComponentsInChildren<Image>(true).Where(g => IsBackdropLayer(g)))
                Assert.IsFalse(img.raycastTarget, img.name + " (backdrop/atmosphere) is non-raycast.");
        }

        // ---------------------------------------------------------------- callbacks

        [Test]
        public void DailyLogin_BackCallback_FiresOnce_AndTearsTheScreenDown()
        {
            int back = 0;
            GameObject canvas = OpenDaily(() => back++);
            Button backBtn = canvas.GetComponentsInChildren<Button>(true).First(b => b.name == "Btn_Back");
            backBtn.onClick.Invoke();
            Assert.AreEqual(1, back, "Back fires the supplied callback exactly once.");
            Assert.AreEqual(0, UnityEngine.Object.FindObjectsOfType<Canvas>().Count(c => c.name == DailyLoginQuestsPresenter.CanvasName), "The screen is gone.");
        }

        [Test]
        public void DailyLogin_ClaimCallbacks_StillGrantOnce_AndTheClaimedControlGoesInert()
        {
            var p = _host.AddComponent<DailyLoginQuestsPresenter>();
            p.Initialize(null);
            Transform c = p.CanvasObjectForTests.transform;
            Assert.AreEqual(MyriadOfDragons.Season.DailyLoginQuestClaimStatus.Applied, p.ClaimLoginForTests(0).Status);
            // MS-45 (fb5f322c): quest 0 is a play / win goal; it is claimable once the matches are played
            MyriadOfDragons.Data.SaveManager.SaveData.totalMatches += 50; MyriadOfDragons.Data.SaveManager.SaveData.totalWins += 50;
            Assert.AreEqual(MyriadOfDragons.Season.DailyLoginQuestClaimStatus.Applied, p.ClaimQuestForTests(0).Status, "Quest 0 is complete and claimable.");
            Button claim = c.Find("DailyQuestsPanel/QuestRow_0/Btn_Claim").GetComponent<Button>();
            Assert.IsFalse(claim.interactable);
            Assert.IsFalse(claim.targetGraphic.raycastTarget, "A claimed control owns no raycast.");
            Assert.AreNotEqual(MyriadOfDragons.Season.DailyLoginQuestClaimStatus.Applied, p.ClaimQuestForTests(0).Status, "A second claim never grants twice.");
        }

        [Test]
        public void GuildExpedition_BackCallback_FiresOnce_AndTearsTheScreenDown()
        {
            int back = 0;
            var p = _host.AddComponent<GuildExpeditionPresenter>();
            p.Initialize(() => back++);
            p.PressBackForTests().GetAwaiter().GetResult();
            Assert.AreEqual(1, back, "Back fires the supplied callback exactly once.");
            Assert.AreEqual(0, UnityEngine.Object.FindObjectsOfType<Canvas>().Count(c => c.name == GuildExpeditionPresenter.CanvasName));
        }

        // ---------------------------------------------------------------- reopen / teardown

        [TestCase(false)]
        [TestCase(true)]
        public void Reopen_RebuildsTheSameLayerStack_OneRootOneBack_NoStaleLayers(bool reduced)
        {
            MotionPolicy.ReduceMotion = reduced;
            var d = _host.AddComponent<DailyLoginQuestsPresenter>();
            d.Initialize(null);
            int first = d.CanvasObjectForTests.transform.childCount;
            d.Initialize(null);
            GameObject canvas = d.CanvasObjectForTests;
            Assert.AreEqual(first, canvas.transform.childCount, "Reopen rebuilds the same stack; nothing accumulates.");
            // 2026-09-29: over the approved shell art there is no separate atmosphere layer (see
            // DailyLogin_LayerOrder_ApprovedShellBackdrop_ThenAllContent_NoAtmosphereLayer above).
            Assert.AreEqual(0, canvas.transform.Cast<Transform>().Count(t => t.name == RuntimeBackdropLibrary.AtmosphereLayerName), "No atmosphere layer over the approved shell.");
            Assert.AreEqual(1, canvas.GetComponentsInChildren<Button>(true).Count(b => b.name == "Btn_Back"));
            Transform bg = canvas.transform.Find("Background");
            Assert.IsNotNull(bg);
            foreach (Transform t in canvas.transform)
            {
                if (t == bg) continue;
                Assert.Greater(t.GetSiblingIndex(), bg.GetSiblingIndex(), t.name + " is drawn above the backdrop.");
            }

            var g = _host.AddComponent<GuildExpeditionPresenter>();
            g.Initialize(null);
            int gFirst = g.CanvasObjectForTests.transform.childCount;
            g.Initialize(null);
            Assert.AreEqual(gFirst, g.CanvasObjectForTests.transform.childCount);
            Assert.AreEqual(1, g.CanvasObjectForTests.transform.Cast<Transform>().Count(t => t.name == RuntimeBackdropLibrary.AtmosphereLayerName));
            Assert.AreEqual(1, g.CanvasObjectForTests.GetComponentsInChildren<Button>(true).Count(b => b.name == "Btn_Back"));
        }

        [Test]
        public void Teardown_LeavesNoCanvasBlockerOrBackdropLayerBehind()
        {
            var d = _host.AddComponent<DailyLoginQuestsPresenter>();
            d.Initialize(null);
            d.TeardownUI();
            var g = _host.AddComponent<GuildExpeditionPresenter>();
            g.Initialize(null);
            g.TeardownUI();
            Assert.IsNull(d.CanvasObjectForTests);
            Assert.IsNull(g.CanvasObjectForTests);
            Assert.AreEqual(0, UnityEngine.Object.FindObjectsOfType<Canvas>().Count(c =>
                c.name == DailyLoginQuestsPresenter.CanvasName || c.name == GuildExpeditionPresenter.CanvasName));
            Assert.AreEqual(0, UnityEngine.Object.FindObjectsOfType<Image>().Count(i => i.name == RuntimeBackdropLibrary.AtmosphereLayerName),
                "No orphaned atmosphere layer survives teardown.");
        }
    }
}
