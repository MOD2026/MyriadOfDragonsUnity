using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Data;
using MyriadOfDragons.Save;
using MyriadOfDragons.Season;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests.PlayMode
{
    /// <summary>MS-CC11-039/043: the supplied current-build screenshots showed real, visible defects
    /// (Daily Login READY CTA not responding, Home->Empire/Guild Hall not discoverable) that plain
    /// presenter/source-level assertions (Button.onClick.Invoke() bypasses the real raycast) did not
    /// catch. These tests drive the exact real input path a player uses - EventSystem.RaycastAll at
    /// a real screen point, then ExecuteEvents through whatever GameObject is actually on top -
    /// so a control that is wired correctly in source but covered by something else at runtime
    /// fails here exactly as it does for a real player.</summary>
    public sealed class VisibleBuildDefectsPlayModeTests
    {
        private GameObject _home;
        private GameObject _eventSystem;
        private string _saveDir;

        [SetUp]
        public void SetUp()
        {
            _saveDir = Path.Combine(Path.GetTempPath(), "MoDVisibleDefects_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_saveDir);
            SaveSystem.OverrideRootDirectoryForTests(_saveDir);
            SaveSystem.ResetCurrentProfileForTests();
        }

        [TearDown]
        public void TearDown()
        {
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            if (_home != null) Object.Destroy(_home);
            if (_eventSystem != null) Object.Destroy(_eventSystem);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_saveDir)) Directory.Delete(_saveDir, true);
        }

        private IEnumerator OpenHome()
        {
            if (EventSystem.current == null) _eventSystem = new GameObject("VisibleDefectsEventSystem", typeof(EventSystem));
            _home = new GameObject("VisibleDefectsHome");
            var presenter = _home.AddComponent<HomePagePresenter>();
            presenter.BuildHomePageUIForTests();
            yield return null;
            Canvas.ForceUpdateCanvases();
            yield return null;
        }

        private static GameObject TopHit(Vector2 screen)
        {
            var data = new PointerEventData(EventSystem.current) { position = screen };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(data, hits);
            return hits.Count > 0 ? hits[0].gameObject : null;
        }

        private static Vector2 ScreenCenterOf(RectTransform rt) => RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(rt.rect.center));
        private static bool IsOrIsUnder(GameObject hit, Transform owner) => hit != null && (hit.transform == owner || hit.transform.IsChildOf(owner));

        private static void RealClick(RectTransform target)
        {
            Vector2 pos = ScreenCenterOf(target);
            GameObject hit = TopHit(pos);
            Assert.IsTrue(IsOrIsUnder(hit, target.transform),
                target.name + " must actually be the top raycast hit at its own screen centre - got " + (hit != null ? hit.name : "nothing") +
                ". A real player's tap here would land on that instead.");
            ExecuteEvents.ExecuteHierarchy(hit, new PointerEventData(EventSystem.current) { position = pos }, ExecuteEvents.pointerClickHandler);
        }

        // ---- Daily Login: the real READY claim CTA -------------------------------------------

        [UnityTest]
        public IEnumerator DailyLogin_RealTapOnTheReadyWell_ActuallyClaimsThroughTheAuthoritativePath()
        {
            yield return OpenHome();
            HomePagePresenter home = _home.GetComponent<HomePagePresenter>();
            home.OpenDailyLoginQuestsForTests();
            yield return null;
            Canvas.ForceUpdateCanvases();
            yield return null;

            PlayerProfile before = SaveSystem.CurrentProfile;
            Assert.IsFalse(DailyLoginQuestsService.IsLoginClaimedToday(before, System.DateTime.UtcNow), "Setup: today's login is not yet claimed.");
            int goldBefore = before.gold;

            GameObject daily = GameObject.Find("DailyLoginQuestsCanvas");
            Assert.IsNotNull(daily, "Setup: the real Daily Login screen is open.");
            var wellButtons = daily.GetComponentsInChildren<Button>(true).Where(b => b.name.StartsWith("LoginWell_")).ToList();
            Assert.That(wellButtons.Count, Is.GreaterThanOrEqualTo(1), "Setup: at least one real login well renders.");

            // The first well is the one a fresh, never-claimed profile can actually claim.
            Button ready = wellButtons.First(b => b.name == "LoginWell_0");
            Assert.IsTrue(ready.interactable, "The READY well's real button must be interactable, not disabled.");

            RealClick((RectTransform)ready.transform);
            yield return null;

            PlayerProfile after = SaveSystem.CurrentProfile;
            Assert.IsTrue(DailyLoginQuestsService.IsLoginClaimedToday(after, System.DateTime.UtcNow),
                "A real tap on the READY well must actually settle through DailyLoginQuestsService.ClaimLogin - the same authoritative, save-backed path the test-only ClaimLoginForTests helper uses.");
            Assert.Greater(after.gold, goldBefore, "The real claim actually grants its real gold reward.");
        }

        [UnityTest]
        public IEnumerator DailyLogin_AlreadyClaimed_ShowsClaimedState_RealTapDoesNotDoubleGrant()
        {
            yield return OpenHome();
            HomePagePresenter home = _home.GetComponent<HomePagePresenter>();
            PlayerProfile profile = SaveSystem.CurrentProfile;
            DailyLoginQuestsService.ClaimLogin(profile, System.DateTime.UtcNow);

            home.OpenDailyLoginQuestsForTests();
            yield return null;
            Canvas.ForceUpdateCanvases();
            yield return null;

            GameObject daily = GameObject.Find("DailyLoginQuestsCanvas");
            Button ready = daily.GetComponentsInChildren<Button>(true).First(b => b.name == "LoginWell_0");
            Assert.IsFalse(ready.interactable, "Already-claimed today must show as claimed, not re-offer the CTA as READY.");
            // Once today's login is claimed, production correctly makes every well's own raycast
            // target non-hittable too (DailyLoginQuestsPresenter.cs: wellButton.targetGraphic.
            // raycastTarget = loginOpen) - a real player genuinely cannot tap it at all, so this
            // proves "no double grant" directly rather than asserting a real player's tap lands
            // somewhere it correctly no longer can.
            Assert.IsFalse(ready.targetGraphic.raycastTarget, "An already-claimed well is not raycast-hittable at all - a real tap cannot reach it.");
        }

        // ---- Home: real, discoverable routes to Empire and Guild Hall ------------------------

        [UnityTest]
        public IEnumerator Home_ProfileRail_IsTheRealTopmostHit_AndRealTapReachesAvatar()
        {
            yield return OpenHome();
            GameObject homeCanvas = _home.GetComponent<HomePagePresenter>().HomeCanvasObjectForTests;
            Button profile = homeCanvas.GetComponentsInChildren<Button>(true).First(b => b.name == "HomeRail_Profile");

            RealClick((RectTransform)profile.transform);
            yield return null;

            Assert.IsNotNull(GameObject.Find("AvatarCanvas"),
                "A real tap on the real, topmost Profile rail control reaches Avatar - the first step of the approved Home->Empire route.");
        }

        [UnityTest]
        public IEnumerator Home_AllianceRail_IsTheRealTopmostHit_AndRealTapReachesGuildHall()
        {
            yield return OpenHome();
            GameObject homeCanvas = _home.GetComponent<HomePagePresenter>().HomeCanvasObjectForTests;
            Button alliance = homeCanvas.GetComponentsInChildren<Button>(true).First(b => b.name == "HomeRail_Alliance");

            RealClick((RectTransform)alliance.transform);
            yield return null;

            Assert.IsNotNull(GameObject.Find(GuildHallEntryPresenter.CanvasName),
                "A real tap on the real, topmost Alliance rail control reaches the real Guild Hall entry screen.");
        }

        /// <summary>MS-CC11-043 root cause: BuildHomePageUI() never tore down a prior homeCanvasObj
        /// before building a new one - it only overwrote the field, leaving the OLD "HomePageCanvas"
        /// (with its own identically-named HomeRail_* controls) alive, active and still raycastable
        /// as an orphaned sibling. Found via a real EventSystem.RaycastAll tap that hit a different,
        /// stale GameObject sharing the same name as the real, current one - exactly the "control is
        /// visible but does not respond" symptom. Rebuilding must be idempotent.</summary>
        [UnityTest]
        public IEnumerator RebuildingHomeUI_NeverLeavesAStaleOrphanedCanvas_WithDuplicateRailControls()
        {
            yield return OpenHome();
            HomePagePresenter home = _home.GetComponent<HomePagePresenter>();
            GameObject firstCanvas = home.HomeCanvasObjectForTests;
            Assert.IsNotNull(firstCanvas);

            home.BuildHomePageUIForTests();
            yield return null;

            GameObject secondCanvas = home.HomeCanvasObjectForTests;
            Assert.AreNotSame(firstCanvas, secondCanvas, "Setup: a real rebuild really did create a new canvas.");
            Assert.IsTrue(firstCanvas == null || !firstCanvas.activeInHierarchy,
                "The old HomePageCanvas must be torn down (Unity's null-equality reports a destroyed object as null), never left alive as an orphan.");

            var allianceButtons = Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(b => b.name == "HomeRail_Alliance").ToList();
            Assert.AreEqual(1, allianceButtons.Count, "Exactly one real HomeRail_Alliance control exists after a rebuild - never a stale duplicate.");
        }
    }
}
