using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests.PlayMode
{
    /// <summary>Real-pointer check that the Settings entry and its controls, and the Guild entry, can actually be tapped: the top raycast hit at each
    /// control's centre must be that control (nothing invisible over it), and the tap must open/act.</summary>
    public class SettingsAndGuildRealClickPlayModeTests
    {
        private string _saveDir;
        private GameObject _host;
        private GameObject _eventSystem;
        private bool _reduceBefore;

        [SetUp]
        public void SetUp()
        {
            _saveDir = Path.Combine(Path.GetTempPath(), "MoDSettingsGuild_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_saveDir);
            SaveSystem.OverrideRootDirectoryForTests(_saveDir);
            SaveSystem.ResetCurrentProfileForTests();
            _reduceBefore = MotionPolicy.ReduceMotion;
            MotionPolicy.ReduceMotion = true;
            if (EventSystem.current == null) _eventSystem = new GameObject("SettingsGuildEventSystem", typeof(EventSystem));
        }

        [TearDown]
        public void TearDown()
        {
            MotionPolicy.ReduceMotion = _reduceBefore;
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            foreach (string n in new[] { "SettingsCanvas", GuildHallEntryPresenter.CanvasName, "QuestsEventsHub" })
            { GameObject g = GameObject.Find(n); if (g != null) Object.DestroyImmediate(g); }
            if (_host != null) Object.Destroy(_host);
            if (_eventSystem != null) Object.Destroy(_eventSystem);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_saveDir)) Directory.Delete(_saveDir, true);
        }

        private static GameObject TopHit(Button button)
        {
            Vector2 pos = RectTransformUtility.WorldToScreenPoint(null, button.transform.position);
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = pos }, hits);
            return hits.Count > 0 ? hits[0].gameObject : null;
        }

        private static void AssertUnobstructed(Button b)
        {
            GameObject hit = TopHit(b);
            Assert.IsNotNull(hit, b.name + " has nothing under the pointer.");
            Assert.IsTrue(hit.transform == b.transform || hit.transform.IsChildOf(b.transform),
                $"'{b.name}' must be the real top hit; got '{hit.name}' (an overlay is covering it).");
        }

        private static void Click(Button b)
        {
            AssertUnobstructed(b);
            Vector2 pos = RectTransformUtility.WorldToScreenPoint(null, b.transform.position);
            ExecuteEvents.ExecuteHierarchy(TopHit(b), new PointerEventData(EventSystem.current) { position = pos }, ExecuteEvents.pointerClickHandler);
        }

        private IEnumerator Home()
        {
            yield return null;
            SaveSystem.Save(new PlayerProfile { totalMatches = 3 });
            SaveSystem.ResetCurrentProfileForTests();
            _host = new GameObject("SettingsGuildHome");
            var home = _host.AddComponent<HomePagePresenter>();
            home.BuildHomePageUIForTests();
            yield return null;
        }

        [UnityTest]
        public IEnumerator HomeSettingsEntry_IsUnobstructed_OpensSettings_AndEverySettingsControlIsTappable()
        {
            yield return Home();
            // 2026-09-29: the real Settings entry point is the "HomeRail_Menu" hit region
            // (HomeArtBoundLayout.Menu) - "Btn_Settings" does not exist in production.
            Button gear = GameObject.Find("HomePageCanvas").GetComponentsInChildren<Button>(false).First(b => b.name == "HomeRail_Menu");
            Click(gear);
            yield return null;

            GameObject settings = GameObject.Find("SettingsCanvas");
            Assert.IsNotNull(settings, "The gear opens Settings.");
            string[] required = { "Btn_Back", "Btn_Logout" };
            var active = settings.GetComponentsInChildren<Button>(false).Where(b => b.interactable).ToList();
            foreach (string name in required) Assert.IsTrue(active.Any(b => b.name == name), name + " is present and enabled.");
            Assert.GreaterOrEqual(active.Count(b => b.name == "Btn_Toggle"), 3, "Audio, Notifications and Reduced Motion toggles.");
            Assert.IsTrue(active.Any(b => b.name.StartsWith("Btn_Language_")), "Language options.");
            foreach (Button b in active) AssertUnobstructed(b);   // sub-screen controls: nothing covers any of them

            // A toggle really acts through a real tap (Reduced Motion, the only one with an observable static): flip and restore.
            Button reduce = settings.transform.Find("SettingsBody/ReducedMotionRow/Btn_Toggle").GetComponent<Button>();
            bool before = MotionPolicy.ReduceMotion;
            Click(reduce);
            Assert.AreNotEqual(before, MotionPolicy.ReduceMotion, "The Reduced Motion toggle responds to a real tap.");
            Click(settings.transform.Find("SettingsBody/ReducedMotionRow/Btn_Toggle").GetComponent<Button>());
            Assert.AreEqual(before, MotionPolicy.ReduceMotion, "and flips back.");

            Click(settings.GetComponentsInChildren<Button>(false).First(b => b.name == "Btn_Back"));
            yield return null;
            yield return new WaitForSeconds(0.6f);
            Assert.IsNull(GameObject.Find("SettingsCanvas"), "Back closes Settings and returns to Home.");
        }

        [UnityTest]
        public IEnumerator GuildEntry_OnTheAllianceRail_IsUnobstructed_AndOpensTheGuildHall()
        {
            // 2026-09-29: Guild routes to Guild Hall directly via the Alliance rail icon - it is no
            // longer a tab buried inside the Quests/Events hub.
            yield return Home();
            Button guild = GameObject.Find("HomePageCanvas").GetComponentsInChildren<Button>(false)
                .First(b => b.name == "HomeRail_Alliance");
            Assert.IsTrue(guild.interactable);
            Click(guild);
            yield return null;

            Assert.IsNotNull(GameObject.Find(GuildHallEntryPresenter.CanvasName), "The Guild card routes into the approved Guild Hall entry.");
            Button action = GameObject.Find(GuildHallEntryPresenter.CanvasName).GetComponentsInChildren<Button>(false).First(b => b.name == "Btn_EntryAction");
            AssertUnobstructed(action);
        }
    }
}
