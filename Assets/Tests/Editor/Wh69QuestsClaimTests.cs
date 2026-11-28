using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Save;
using MyriadOfDragons.Season;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>WH-69: the Quests / Daily Login screen keeps its art at native aspect (nothing stretched) and the login claim plays a short, skippable claim moment (Reduced Motion: one still).</summary>
    public class Wh69QuestsClaimTests
    {
        private readonly List<UnityEngine.Object> _spawned = new List<UnityEngine.Object>();
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDWh69_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (UnityEngine.Object o in _spawned) if (o != null) UnityEngine.Object.DestroyImmediate(o);
            _spawned.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private static void Settle(GameObject canvas)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                canvas.GetComponent<RectTransform>().sizeDelta = new Vector2(1920f, 1080f);
                Canvas.ForceUpdateCanvases();
                foreach (RectTransform rt in canvas.GetComponentsInChildren<RectTransform>(true).OrderByDescending(r => r.GetComponentsInParent<Transform>(true).Length))
                    LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
            }
        }

        private void Capture(string name, Canvas canvas)
        {
            string tag = Environment.GetEnvironmentVariable("MOCK_TAG");
            if (string.IsNullOrEmpty(tag)) tag = "work";
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "artifacts", "quests_" + tag);
            Directory.CreateDirectory(dir);
            var camGo = new GameObject("Wh69Camera"); _spawned.Add(camGo);
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.05f, 0.05f, 0.07f, 1f); cam.orthographic = true;
            var rt = new RenderTexture(1920, 1080, 24);
            cam.targetTexture = rt;
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 1f;
            foreach (CanvasGroup cg in canvas.GetComponentsInChildren<CanvasGroup>(true)) cg.alpha = 1f;
            Canvas.ForceUpdateCanvases();
            cam.Render();
            RenderTexture prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            cam.targetTexture = null; rt.Release(); UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(tex);
        }

        private DailyLoginQuestsPresenter OpenQuests(System.Action onBack = null)
        {
            var go = new GameObject("Wh69Quests"); _spawned.Add(go);
            var p = go.AddComponent<DailyLoginQuestsPresenter>();
            p.Initialize(onBackToHome: onBack);
            Settle(p.CanvasObjectForTests);
            return p;
        }

        private static Rect Px(Canvas canvas, Transform t)
        {
            var crt = (RectTransform)canvas.transform;
            Rect cr = crt.rect;
            var c = new Vector3[4]; ((RectTransform)t).GetWorldCorners(c);
            Vector2 a = crt.InverseTransformPoint(c[0]), b = crt.InverseTransformPoint(c[2]);
            return Rect.MinMaxRect((a.x - cr.xMin) / cr.width * 1920f, (cr.yMax - b.y) / cr.height * 1080f, (b.x - cr.xMin) / cr.width * 1920f, (cr.yMax - a.y) / cr.height * 1080f);
        }

        private static Transform Moment(DailyLoginQuestsPresenter p) => p.CanvasObjectForTests == null ? null : p.CanvasObjectForTests.transform.Find("ClaimMoment");

        // ---------------------------------------------------------------------------------------------- (1) nothing is stretched

        [Test]
        public void Quests_Art_KeepsItsNativeAspect_AndTextSitsInItsMeasuredFields()
        {
            DailyLoginQuestsPresenter p = OpenQuests();
            Canvas canvas = p.CanvasObjectForTests.GetComponent<Canvas>();
            Transform c = canvas.transform;

            if (p.IsPopupForTests)
            {
                Assert.IsNotNull(c.Find("Popup"), "the popup owns the daily-login surface");
                for (int i = 0; i < DailyLoginQuestsService.LoginWellCount; i++)
                {
                    Transform chip = c.Find("LoginDay_" + i);
                    Assert.IsNotNull(chip, "popup day chip " + i);
                    Assert.IsNotNull(chip.Find("Day"), "popup day label " + i);
                    Assert.IsNotNull(chip.Find("Reward"), "popup reward label " + i);
                }
                for (int i = 0; i < DailyLoginQuestsService.QuestSlotCount; i++)
                    Assert.IsNotNull(c.Find("QuestTitle_" + i), "popup quest title " + i);
                return;
            }

            // the day panel is drawn at its native aspect (606x251), the cards in its six cells at theirs
            Rect panel = Px(canvas, c.Find("DailyLoginPanel/LoginSection"));
            Assert.AreEqual(606f / 251f, panel.width / panel.height, 0.02f, "the six-cell panel keeps its native aspect");
            for (int i = 0; i < 6; i++)
            {
                Transform well = c.Find("DailyLoginPanel/StreakViewport/StreakNodes/LoginWell_" + i);
                Rect w = Px(canvas, well);
                Assert.IsTrue(panel.Contains(w.min) && panel.Contains(w.max - new Vector2(0.01f, 0.01f)), "day " + i + " stands inside the panel");
                Image card = well.Find("DayCard").GetComponent<Image>();
                Rect cr = Px(canvas, card.transform);
                Assert.AreEqual(card.sprite.rect.width / card.sprite.rect.height, cr.width / cr.height, 0.03f, "day card " + i + " keeps its aspect");
                Assert.IsTrue(w.Contains(cr.min) && w.Contains(cr.max - new Vector2(0.01f, 0.01f)), "day card " + i + " is inside its well");
            }

            // the quest rows: the plate keeps its native aspect (1269x159), the title sits over the title bar (ABOVE the progress groove), nothing is squashed
            for (int i = 0; i < 3; i++)
            {
                Transform row = c.Find("DailyQuestsPanel/QuestRow_" + i);
                Image plate = row.Find("Plate").GetComponent<Image>();
                Rect pr = Px(canvas, plate.transform);
                Assert.AreEqual(plate.sprite.rect.width / plate.sprite.rect.height, pr.width / pr.height, 0.03f, "quest row " + i + " plate keeps its aspect");
                Rect title = Px(canvas, row.Find("QuestCopy")), groove = Px(canvas, row.Find("ProgressBar"));
                Assert.Less(title.center.y, groove.center.y, "quest " + i + ": the title is above the progress groove (a top-left field, not flipped)");
                Assert.IsTrue(pr.Contains(title.min) && pr.Contains(title.max - new Vector2(0.01f, 0.01f)), "quest " + i + ": the title is on its plate");
                Assert.GreaterOrEqual(title.height, 20f, "quest title is not squashed");
            }
            LayoutAudit.Report audit = LayoutAudit.Scan(c);
            Assert.AreEqual(0, audit.TextOverlaps, "no overlapping texts");
            Assert.AreEqual(0, audit.TextOutsidePlate, "no text outside its plate");
        }

        // ---------------------------------------------------------------------------------------------- (2) the claim moment

        [Test]
        public void ClaimTimeline_RisesThenFades_AndReducedMotionIsOneStaticStill()
        {
            Assert.AreEqual(0f, LoginClaimTimeline.CardAlpha(0f, false), 0.001f);
            Assert.AreEqual(1f, LoginClaimTimeline.CardAlpha(0.5f, false), 0.001f);
            Assert.Less(LoginClaimTimeline.CardOffsetY(0f, false), 0f, "the card starts below its place");
            Assert.AreEqual(0f, LoginClaimTimeline.CardOffsetY(LoginClaimTimeline.RiseEnd, false), 0.01f, "and has risen into it");
            Assert.AreEqual(1f, LoginClaimTimeline.OverlayAlpha(1.0f, false), 0.001f);
            Assert.AreEqual(0f, LoginClaimTimeline.OverlayAlpha(LoginClaimTimeline.Total, false), 0.001f, "the overlay has faded at the end");
            Assert.IsFalse(LoginClaimTimeline.Done(1.9f, false)); Assert.IsTrue(LoginClaimTimeline.Done(2f, false));
            Assert.IsFalse(LoginClaimTimeline.BurstDue(0.1f, false, false), "the burst starts after the card rises"); Assert.IsTrue(LoginClaimTimeline.BurstDue(0.4f, false, false));
            Assert.IsFalse(LoginClaimTimeline.BurstDue(1f, false, true), "once only");
            // Reduced Motion: the finished card at once, no rise, no fade, the burst is the one still
            Assert.AreEqual(1f, LoginClaimTimeline.CardAlpha(0f, true)); Assert.AreEqual(0f, LoginClaimTimeline.CardOffsetY(0f, true)); Assert.AreEqual(1f, LoginClaimTimeline.OverlayAlpha(1.4f, true));
            Assert.IsTrue(LoginClaimTimeline.BurstDue(0f, true, false)); Assert.IsTrue(LoginClaimTimeline.Done(LoginClaimTimeline.ReducedTotal, true));
            Assert.LessOrEqual(LoginClaimTimeline.ReducedTotal, LoginClaimTimeline.Total, "the reduced moment is not longer");
        }

        private static DailyLoginQuestClaimResult Granted() => new DailyLoginQuestClaimResult
        {
            Status = DailyLoginQuestClaimStatus.Applied, SlotIndex = 0, GoldGranted = 100, MaterialsGranted = 5, StaminaGranted = 10
        };

        [Test]
        public void LoginClaim_PlaysTheMoment_BeforeTheNextScreen_AndASkipEndsItOnce()
        {
            int back = 0;
            DailyLoginQuestsPresenter p = OpenQuests(() => back++);
            p.ClaimFromButtonForTests(Granted(), loginMoment: true);
            Transform moment = Moment(p);
            Assert.IsNotNull(moment, "a login claim shows the claim moment");
            Assert.AreEqual(0, back, "the next screen waits for the moment");
            Assert.IsNotNull(moment.Find("RewardCard/RewardAmount_Gold"), "it shows the real granted rewards");
            StringAssert.Contains("100", moment.Find("RewardCard/RewardAmount_Gold").GetComponent<Text>().text);
            Assert.IsTrue(moment.GetComponent<Image>().raycastTarget, "it blocks taps on the page beneath");
            Assert.IsNotNull(moment.Find("RewardCard/Medallion").GetComponent<Image>().sprite, "the DailyLogin3DV1 claimed medallion");

            moment.GetComponent<DailyLoginClaimMoment>().Tick(0.45f); // past the burst point
            Assert.IsNotNull(moment.GetComponentInChildren<RewardFxPlayer>(), "the existing RewardFx burst plays");
            moment.GetComponent<DailyLoginClaimMoment>().Skip();
            Assert.IsNull(Moment(p), "a tap skips it");
        }

        [Test]
        public void QuestClaim_DoesNotPlayTheLoginMoment()
        {
            DailyLoginQuestsPresenter p = OpenQuests();
            p.ClaimFromButtonForTests(Granted(), loginMoment: false);
            Assert.IsNull(Moment(p), "only the login claim plays the moment");
        }

        [Test]
        public void ReducedMotion_ShowsTheFinishedCardAtOnce_WithOneStillBurst_AndStillSkips()
        {
            bool prior = MotionPolicy.ReduceMotion;
            MotionPolicy.ReduceMotion = true;
            try
            {
                DailyLoginQuestsPresenter p = OpenQuests();
                p.ClaimFromButtonForTests(Granted(), loginMoment: true);
                Transform moment = Moment(p);
                Assert.IsNotNull(moment);
                var m = moment.GetComponent<DailyLoginClaimMoment>();
                m.Tick(0f);
                Assert.AreEqual(1f, m.CardGroupForTests.alpha, 0.001f, "the finished card at once");
                Assert.AreEqual(0f, m.CardForTests.anchoredPosition.y, 0.001f, "no rise");
                RewardFxPlayer[] fx = moment.GetComponentsInChildren<RewardFxPlayer>();
                Assert.AreEqual(1, fx.Length, "one burst");
                Assert.AreEqual(1, fx[0].GetComponentsInChildren<Image>().Count(i => i.name.StartsWith("Fx_")), "of one still frame");
                m.Skip();
                Assert.IsNull(Moment(p), "a tap still skips it");
            }
            finally { MotionPolicy.ReduceMotion = prior; }
        }

        [Test]
        public void TheMomentEndsOnItsOwn_AfterItsDuration_AndTheNextScreenFollows()
        {
            int back = 0;
            DailyLoginQuestsPresenter p = OpenQuests(() => back++);
            // everything claimable is claimed so the page returns Home after the moment (login claimed, no quest ready)
            MyriadOfDragons.Data.SaveManager.SaveData.lastLoginClaimUtcDate = DateTime.UtcNow.ToString("yyyy-MM-dd");
            p.ClaimFromButtonForTests(Granted(), loginMoment: true);
            Transform moment = Moment(p);
            Assert.IsNotNull(moment);
            moment.GetComponent<DailyLoginClaimMoment>().Tick(LoginClaimTimeline.Total + 0.01f);
            Assert.IsNull(Moment(p));
            Assert.AreEqual(1, back, "the next screen follows when the moment ends");
        }

        [Test]
        public void Quests_And_ClaimMoment_AreCapturedForTheProof()
        {
            var go = new GameObject("Wh69Quests"); _spawned.Add(go);
            var p = go.AddComponent<DailyLoginQuestsPresenter>();
            p.Initialize(onBackToHome: null, onGoCampaign: () => { }); // GO is shown when the screen can open the Campaign map
            Settle(p.CanvasObjectForTests);
            Canvas canvas = p.CanvasObjectForTests.GetComponent<Canvas>();
            Capture("quests", canvas);
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "artifacts", "quests_" + (Environment.GetEnvironmentVariable("MOCK_TAG") ?? "work"));
            File.WriteAllText(Path.Combine(dir, "rects_quests.txt"), MockProofCapture.DumpRects(canvas));
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            p.ClaimFromButtonForTests(Granted(), loginMoment: true);
            var m = Moment(p).GetComponent<DailyLoginClaimMoment>();
            m.Tick(0.7f);
            Settle(p.CanvasObjectForTests);
            Capture("claim_moment", canvas);
            m.Skip();
            Assert.Pass();
        }
    }
}
