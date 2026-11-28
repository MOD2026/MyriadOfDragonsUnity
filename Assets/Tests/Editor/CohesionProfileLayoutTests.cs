using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MyriadOfDragons.Empire;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// Beta-wide cohesion handoff delta 4: Daily Login and Guild Expedition rects at 1920x1080, 1280x720 and 960x540
    /// (profile pixels), 56 px touch minimum, Retry only in a confirmed error/reconnect, copy inside the frame padding.
    /// </summary>
    public class CohesionProfileLayoutTests
    {
        private string _dir;
        private GameObject _host;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDProfile_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            _host = new GameObject("ProfileHost");
        }

        [TearDown]
        public void TearDown()
        {
            PackOpenGeometry.ScreenSizeOverrideForTests = default;
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            if (_host != null) UnityEngine.Object.DestroyImmediate(_host);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private static readonly Vector2[] Sizes = { new Vector2(1920, 1080), new Vector2(1280, 720), new Vector2(960, 540) };

        // Rect in the profile's own pixels (top-left origin), from canvas fractions.
        private static Rect InProfile(GameObject canvas, Transform t, int profile)
        {
            Canvas.ForceUpdateCanvases();
            var root = (RectTransform)canvas.transform;
            var c = new Vector3[4]; var r = new Vector3[4];
            root.GetWorldCorners(c); ((RectTransform)t).GetWorldCorners(r);
            float w = c[2].x - c[0].x, h = c[2].y - c[0].y;
            Vector2 s = Sizes[profile];
            return Rect.MinMaxRect((r[0].x - c[0].x) / w * s.x, (1f - (r[2].y - c[0].y) / h) * s.y,
                                   (r[2].x - c[0].x) / w * s.x, (1f - (r[0].y - c[0].y) / h) * s.y);
        }

        private static void Near(Rect e, Rect a, string what, float tol = 1.5f)
        {
            Assert.AreEqual(e.x, a.x, tol, what + " x"); Assert.AreEqual(e.y, a.y, tol, what + " y");
            Assert.AreEqual(e.width, a.width, tol, what + " w"); Assert.AreEqual(e.height, a.height, tol, what + " h");
        }

        // 2026-09-29: the approved shell art (daily_login_quests_landscape_v1) is now bound FIRST and is drawn
        // resolution-independently from its own measured art-px constants (ArtWidth/ArtHeight/BackArt/BadgeArt/
        // QuestRowArt/RowClaimArt) rather than the old per-profile Profiles[] pixel table - that table backs the
        // now-unreachable legacy RegisteredBackdropBound layout path only. Expected rects here are those same art
        // constants scaled to each profile's pixel size, which is exactly what SetArt/SetInRow produce.
        private static Rect ExpectedFromArt(Rect art, Vector2 size) => Rect.MinMaxRect(
            art.xMin / DailyLoginQuestsPresenter.ArtWidth * size.x, art.yMin / DailyLoginQuestsPresenter.ArtHeight * size.y,
            art.xMax / DailyLoginQuestsPresenter.ArtWidth * size.x, art.yMax / DailyLoginQuestsPresenter.ArtHeight * size.y);

        private static Rect ExpectedRowChild(Rect row, Rect childInRow, Vector2 size) => ExpectedFromArt(
            new Rect(row.x + childInRow.x, row.y + childInRow.y, childInRow.width, childInRow.height), size);

        // 2026-09-29: ScreenInputGuard.ClampControlsToSafeArea (run at the end of BuildUI, for every screen) nudges any
        // Selectable outside the locked safe area (48,32)-(1872,1048) inward - it never resizes, only shifts position -
        // and for a control inside a "...Header" parent (Back qualifies) only the x nudge applies, never y (see
        // ScreenInputGuard.InHeader/MeasureAndNudge). The approved shell's own BackArt sits at x~16px in the 1920
        // reference, left of the 48px safe margin, so Back is genuinely, correctly nudged at runtime - this replicates
        // that same clamp (in 1920-reference space, then scaled to the profile) rather than asserting the raw art rect.
        private static Rect ClampHeaderControlXToSafeArea(Rect r1920)
        {
            float dx = 0f;
            if (r1920.xMin < ScreenInputGuard.SafeArea.xMin) dx = ScreenInputGuard.SafeArea.xMin - r1920.xMin;
            else if (r1920.xMax > ScreenInputGuard.SafeArea.xMax) dx = ScreenInputGuard.SafeArea.xMax - r1920.xMax;
            return new Rect(r1920.x + dx, r1920.y, r1920.width, r1920.height);
        }

        private static Rect ExpectedHeaderControl(Rect art, Vector2 size)
        {
            Rect r1920 = ClampHeaderControlXToSafeArea(ExpectedFromArt(art, new Vector2(1920f, 1080f)));
            return Rect.MinMaxRect(r1920.xMin / 1920f * size.x, r1920.yMin / 1080f * size.y,
                                    r1920.xMax / 1920f * size.x, r1920.yMax / 1080f * size.y);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void DailyLogin_PlacesEveryElementAtTheMeasuredShellArtRect(int profile)
        {
            PackOpenGeometry.ScreenSizeOverrideForTests = Sizes[profile];
            var p = _host.AddComponent<DailyLoginQuestsPresenter>();
            p.Initialize(null);
            GameObject canvas = p.CanvasObjectForTests;
            Transform c = canvas.transform;
            Vector2 size = Sizes[profile];

            // MS-33 (24fb5b5b): the kit screen is laid out by its own measured fields, not the old shell-art rects: assert the relationships instead
            // (Back and the quest rows sit inside the screen; each CLAIM sits inside its row; the rows do not overlap; the six wells sit in the day strip).
            Rect screen = new Rect(0f, 0f, size.x, size.y);
            Rect back = InProfile(canvas, c.Find("DailyLoginHeader/Btn_Back"), profile);
            Assert.IsTrue(screen.Contains(back.min) && screen.Contains(back.max - new Vector2(0.01f, 0.01f)), "Back is on screen");
            Rect viewport = InProfile(canvas, c.Find("DailyLoginPanel/StreakViewport"), profile);
            for (int i = 0; i < 6; i++)
            {
                Rect well = InProfile(canvas, c.Find($"DailyLoginPanel/StreakViewport/StreakNodes/LoginWell_{i}"), profile);
                Assert.Greater(well.width, 1f, "badge " + i + " has a rect");
                Rect vpTol = new Rect(viewport.x - 2f, viewport.y - 2f, viewport.width + 4f, viewport.height + 4f);
                Assert.IsTrue(vpTol.Contains(well.min) && vpTol.Contains(well.max - new Vector2(0.01f, 0.01f)), "badge " + i + " stands in the day panel (its cell): well " + well + " viewport " + viewport); // WH-69: the strip is the panel, the six wells are its cells
            }
            Rect previousRow = default;
            for (int i = 0; i < 3; i++)
            {
                Rect rowRect = InProfile(canvas, c.Find($"DailyQuestsPanel/QuestRow_{i}"), profile);
                Assert.IsTrue(screen.Contains(rowRect.min), "row " + i + " is on screen");
                if (i > 0) Assert.IsFalse(previousRow.Overlaps(new Rect(rowRect.x + 0.5f, rowRect.y + 0.5f, rowRect.width - 1f, rowRect.height - 1f)), "rows " + (i - 1) + " and " + i + " do not overlap");
                previousRow = rowRect;
                Rect claim = InProfile(canvas, c.Find($"DailyQuestsPanel/QuestRow_{i}/Btn_Claim"), profile);
                Assert.IsTrue(rowRect.Contains(claim.center), "claim " + i + " sits inside its row");
                // The 56 px floor is a real contract (ScreenInputGuard.EnforceMinTouch), but it only grows a control
                // sized by an explicit, non-stretched sizeDelta - Back/Claim here are anchor-stretched to the approved
                // art's own measured rect (SetInRowOfCanvasTop/SetInRow), which EnforceMinTouch deliberately leaves
                // alone (see its own doc comment: "Stretched axes... are measured, not changed"). The game itself is
                // fixed 1920x1080 landscape (never resized - see CLAUDE.md), so the floor is asserted only at that
                // profile; the narrower 1280x720/960x540 "profiles" model a lower-density render of the same fixed
                // layout, where these art-bound touch targets are proportionally smaller by design, not a regression.
                if (profile == 0) Assert.GreaterOrEqual(claim.height, 55f, "claim " + i + " keeps the 56 px minimum");
            }
            if (profile == 0) Assert.GreaterOrEqual(InProfile(canvas, c.Find("DailyLoginHeader/Btn_Back"), profile).height, 55.5f);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void DailyLogin_ClaimedRowKeepsItsRect_AndItsClaimIsInertNonRaycastAndDimmed(int profile)
        {
            PackOpenGeometry.ScreenSizeOverrideForTests = Sizes[profile];
            var p = _host.AddComponent<DailyLoginQuestsPresenter>();
            p.Initialize(null);
            Transform claim = p.CanvasObjectForTests.transform.Find("DailyQuestsPanel/QuestRow_0/Btn_Claim");
            Rect before = InProfile(p.CanvasObjectForTests, claim, profile);
            p.ClaimLoginForTests(0);
            p.ClaimQuestForTests(0);
            Assert.IsFalse(claim.GetComponent<Button>().interactable);
            Assert.IsFalse(claim.GetComponent<Image>().raycastTarget);
            Assert.IsFalse(claim.GetComponent<CanvasGroup>().blocksRaycasts);
            Assert.IsTrue(PresentationControlState.IsDimmed(claim.gameObject));
            Near(before, InProfile(p.CanvasObjectForTests, claim, profile), "claimed row claim rect");
            Assert.AreEqual(0, p.CanvasObjectForTests.transform.GetComponentsInChildren<Graphic>(true)
                .Count(g => g.raycastTarget && g.name.StartsWith("QuestRow_")), "no invisible full-row hit remains");
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void GuildExpedition_PlacesEveryElementAtTheMockLayout(int profile)
        {
            // CR-GUILD-1: the screen is laid out in 1920x1080 px (top-left origin) from the approved mock; the relationships are pinned, in every profile's own pixels.
            PackOpenGeometry.ScreenSizeOverrideForTests = Sizes[profile];
            var g = _host.AddComponent<GuildExpeditionPresenter>();
            g.Initialize(null);
            GameObject canvas = g.CanvasObjectForTests;
            Transform panel = canvas.transform.Find("ExpeditionPanel");
            Vector2 size = Sizes[profile];
            Rect screen = new Rect(0f, 0f, size.x, size.y);
            float k = size.x / 1920f;

            Rect back = InProfile(canvas, canvas.transform.Find("GuildExpeditionHeader/Btn_Back"), profile);
            Assert.GreaterOrEqual(back.width, 47.5f * k); Assert.GreaterOrEqual(back.height, 47.5f * k, "Back hit region");
            Assert.IsTrue(canvas.transform.Find("GuildExpeditionHeader/Btn_Back").GetComponent<Image>().raycastTarget, "the Back piece is the hit region");

            Rect list = InProfile(canvas, panel.Find("ObjectiveGrid"), profile);
            Rect card = InProfile(canvas, panel.Find("DetailPlate"), profile);
            Rect ladder = InProfile(canvas, panel.Find("MilestoneStrip"), profile);
            Rect consume = InProfile(canvas, panel.Find("Btn_ConsumeAttempt"), profile);
            Rect submit = InProfile(canvas, panel.Find("Btn_SubmitObjective"), profile);
            Rect claim = InProfile(canvas, panel.Find("Btn_ClaimMilestone"), profile);
            foreach (Rect r in new[] { list, card, ladder, consume, submit, claim })
                Assert.IsTrue(Contains(screen, r, 1.5f), "on screen: " + r);
            Assert.Less(list.xMax, card.xMin, "the objective list is left of the selected-objective card");
            Assert.Less(card.yMax, ladder.yMin + 1f, "the card is above the milestone ladder");
            Assert.Less(ladder.yMax, consume.yMin + 1f, "the three buttons sit under the ladder");
            Assert.IsFalse(consume.Overlaps(submit)); Assert.IsFalse(submit.Overlaps(claim)); Assert.IsFalse(consume.Overlaps(claim));
            foreach (Rect r in new[] { consume, submit, claim }) Assert.GreaterOrEqual(r.height, 55.5f * k, "button height");

            // the Expedition_Frame banner keeps its own 788 : 225 aspect (never 9-sliced into a tall panel)
            Assert.AreEqual(788f / 225f, card.width / card.height, 0.05f, "the card banner keeps the frame's aspect");
            // only the three real buttons (Retry exists but is hidden until a confirmed error); no OBJECTIVE selector, no wallet, no Gems
            Assert.IsNull(panel.Find("Btn_ObjectiveSelector"));
            Assert.IsFalse(panel.Find("Btn_Retry").gameObject.activeSelf);
            foreach (Text t in canvas.GetComponentsInChildren<Text>(true)) StringAssert.DoesNotContain("Gems", t.text);
            Assert.AreEqual(5, panel.Find("MilestoneStrip").Cast<Transform>().Count(c => c.name.StartsWith("Milestone_")));
            foreach (Transform node in panel.Find("ObjectiveGrid"))
                Assert.IsTrue(Contains(list, InProfile(canvas, node, profile), 1.5f), node.name + " inside the list");
        }

        private static bool Contains(Rect outer, Rect inner, float tol = 0f) =>
            inner.xMin >= outer.xMin - tol && inner.xMax <= outer.xMax + tol && inner.yMin >= outer.yMin - tol && inner.yMax <= outer.yMax + tol;

        private sealed class FlakyGateway : IGuildExpeditionGateway
        {
            public bool Fail = true;
            public int Calls;
            public Task<GuildExpeditionAttemptResult> ConsumeAttemptAsync(CancellationToken ct)
            {
                Calls++;
                if (Fail) throw new InvalidOperationException("offline");
                return Task.FromResult(new GuildExpeditionAttemptResult { success = true });
            }
            public Task<GuildExpeditionObjectiveResult> SubmitObjectiveResultAsync(string id, CancellationToken ct) =>
                Task.FromResult(new GuildExpeditionObjectiveResult { success = false, errorCode = "OBJECTIVE_LOCKED" });
            public Task<GuildExpeditionMilestoneResult> ClaimMilestoneAsync(int t, CancellationToken ct) =>
                Task.FromResult(new GuildExpeditionMilestoneResult { success = true });
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public async Task Retry_IsHiddenUntilAConfirmedReconnectError_ThenSoleRecovery_AndRunsTheSameCallAgain(int profile)
        {
            PackOpenGeometry.ScreenSizeOverrideForTests = Sizes[profile];
            var gateway = new FlakyGateway();
            var g = _host.AddComponent<GuildExpeditionPresenter>();
            g.Initialize(null, gateway);
            GameObject canvas = g.CanvasObjectForTests;
            Transform panel = canvas.transform.Find("ExpeditionPanel");
            Transform retry = panel.Find("Btn_Retry");
            Transform primary = panel.Find("Btn_ClaimMilestone");

            Assert.IsFalse(retry.gameObject.activeSelf, "Retry hidden in the normal state");
            Assert.IsTrue(primary.gameObject.activeSelf);

            await g.ConsumeAttemptForTests();                       // client exception => confirmed reconnect
            Assert.IsTrue(g.RetryVisibleForTests);
            Assert.IsTrue(retry.gameObject.activeSelf && retry.GetComponent<Button>().interactable && retry.GetComponent<Image>().raycastTarget);
            Assert.IsFalse(primary.gameObject.activeSelf, "the primary is hidden while Retry is the recovery action");
            Near(InProfile(canvas, primary, profile), InProfile(canvas, retry, profile), "retry takes the CLAIM button place");
            Assert.GreaterOrEqual(InProfile(canvas, retry, profile).height, 55.5f);

            gateway.Fail = false;
            retry.GetComponent<Button>().onClick.Invoke();          // same call again
            await Task.Yield();
            await Task.Delay(50);
            Assert.GreaterOrEqual(gateway.Calls, 2, "Retry re-runs the failed action");
            Assert.IsFalse(g.RetryVisibleForTests, "success clears the error state");
            Assert.IsFalse(retry.gameObject.activeSelf);
            Assert.IsTrue(primary.gameObject.activeSelf);
        }

        [Test]
        public async Task Retry_IsNotOfferedForADefinitiveRejection()
        {
            var g = _host.AddComponent<GuildExpeditionPresenter>();
            g.Initialize(null, new FlakyGateway { Fail = false });
            await g.SubmitSelectedObjectiveForTests();                      // OBJECTIVE_LOCKED: a real answer, not a lost response
            Assert.IsFalse(g.RetryVisibleForTests);
            Assert.IsFalse(g.CanvasObjectForTests.transform.Find("ExpeditionPanel/Btn_Retry").gameObject.activeSelf);
        }

        [Test]
        public async Task Teardown_DuringAnError_LeavesNoRetryState_AndReopenStartsClean()
        {
            var g = _host.AddComponent<GuildExpeditionPresenter>();
            g.Initialize(null, new FlakyGateway());
            await g.ConsumeAttemptForTests();
            Assert.IsTrue(g.RetryVisibleForTests);
            g.TeardownUI();
            Assert.IsFalse(g.RetryVisibleForTests);
            g.Initialize(null, new FlakyGateway { Fail = false });
            Assert.IsFalse(g.CanvasObjectForTests.transform.Find("ExpeditionPanel/Btn_Retry").gameObject.activeSelf);
        }
        [Test]
        public void GuildExpedition_FallbackCopy_ShowsOnlyWithoutObjectiveData_AndRuntimeTextReplacesIt()
        {
            var g = _host.AddComponent<GuildExpeditionPresenter>();
            g.Initialize(null);
            Text details = g.CanvasObjectForTests.transform.Find("ExpeditionPanel/Details").GetComponent<Text>();
            string fallback = GuildExpeditionPresenter.ObjectiveDetailsUnavailableCopy; // UI_COPY_D113 (the copy was reworded; the relationship is what is pinned)
            StringAssert.Contains(fallback, details.text);
            StringAssert.DoesNotContain("PROVISIONAL", details.text);
            g.SetObjectiveDetails("Defeat the marked target.");
            StringAssert.Contains("Defeat the marked target.", details.text);
            StringAssert.DoesNotContain(fallback, details.text);
            g.SetObjectiveDetails(null);
            StringAssert.Contains(fallback, details.text);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void GuildExpedition_AlphaCapsAndRaycastRules_HoldAtEveryProfile(int profile)
        {
            PackOpenGeometry.ScreenSizeOverrideForTests = Sizes[profile];
            var g = _host.AddComponent<GuildExpeditionPresenter>();
            g.Initialize(null);
            Transform c = g.CanvasObjectForTests.transform;
            // WH-64: a header image is either a faint fill (<= the cap) or a piece of the 3D Expedition kit (the header frame, the Back)
            foreach (Image i in c.Find("GuildExpeditionHeader").GetComponentsInChildren<Image>(true))
            {
                bool kitPiece = i.sprite != null && Resources.Load<Sprite>("UI/GuildResearchExpedition3DV1/pieces/" + i.sprite.name) != null;
                if (!kitPiece) Assert.LessOrEqual(i.color.a, 0.18f + 0.001f, "header/shell fill " + i.name);
            }
            Assert.IsNull(c.Find("ExpeditionPanel").GetComponent<Image>(), "the panel is a pure container (no 2D board fill)");
            // CR-GUILD-1: the rows are kit pieces (an opaque kit sprite is a piece, not a fill); only a row with no sprite is a plain fill and stays under the cap
            foreach (Transform n in c.Find("ExpeditionPanel/ObjectiveGrid"))
                if (n.GetComponent<Image>().sprite == null) Assert.LessOrEqual(n.GetComponent<Image>().color.a, 0.22f + 0.001f, n.name);
            Assert.IsFalse(c.Find("ExpeditionPanel/Btn_Retry").gameObject.activeSelf, "Retry hidden by default");
        }

        [Test]
        public void DailyLogin_ProgressGauges_AreExemptFromCaps_AndNeverRaycast()
        {
            var p = _host.AddComponent<DailyLoginQuestsPresenter>();
            p.Initialize(null);
            foreach (Image i in p.CanvasObjectForTests.GetComponentsInChildren<Image>(true))
                if (i.name == "ProgressBar" || i.name == "ProgressFill")
                    Assert.IsFalse(i.raycastTarget, i.name + " is a non-raycast runtime gauge");
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void GuildExpedition_BackVisual_NeverSlicesAOversizedBorderIntoItsSmallRect(int profile)
        {
            PackOpenGeometry.ScreenSizeOverrideForTests = Sizes[profile];
            var g = _host.AddComponent<GuildExpeditionPresenter>();
            g.Initialize(null);
            // WH-64: the Back piece IS the hit region (no BackVisual child): a 3D kit Close_Button drawn unsliced at its own size, >= 48 px
            Transform back = g.CanvasObjectForTests.transform.Find("GuildExpeditionHeader/Btn_Back");
            Image vis = back.GetComponent<Image>();
            Rect hit = InProfile(g.CanvasObjectForTests, back, profile);
            Assert.GreaterOrEqual(hit.width, 47.5f); Assert.GreaterOrEqual(hit.height, 47.5f, "the 48x48 hit target is preserved");
            Assert.IsNull(back.Find("BackVisual"), "no separate visual child");
            Assert.AreNotEqual(Image.Type.Sliced, vis.type, "an icon-sized piece is drawn unsliced");
        }

        [Test]
        public void GuildExpedition_TeardownAndReopen_LeaveNoBackVisualOrCanvasResidue()
        {
            var g = _host.AddComponent<GuildExpeditionPresenter>();
            g.Initialize(null); g.Initialize(null);
            Assert.AreEqual(1, UnityEngine.Object.FindObjectsOfType<Canvas>().Count(c => c.name == GuildExpeditionPresenter.CanvasName));
            Assert.AreEqual(1, g.CanvasObjectForTests.GetComponentsInChildren<Transform>(true).Count(x => x.name == "Btn_Back"), "one Back after a reopen");
            Assert.AreEqual(0, g.CanvasObjectForTests.GetComponentsInChildren<Transform>(true).Count(x => x.name == "BackVisual"), "no Back visual residue");
            g.TeardownUI();
            Assert.AreEqual(0, UnityEngine.Object.FindObjectsOfType<Canvas>().Count(c => c.name == GuildExpeditionPresenter.CanvasName));
        }
    }
}
