using System.Collections;
using System.IO;
using System.Linq;
using MyriadOfDragons.Data;
using MyriadOfDragons.Frontier;
using MyriadOfDragons.Save;
using MyriadOfDragons.Story;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>Home pillars reach their own destinations directly (Empire, Guild, World Map), and Back from a World Map
    /// opened on Home returns to Home - the previous screen - rather than the Empire shell underneath it.</summary>
    public sealed class HomePillarNavigationPlayModeTests
    {
        private string _dir;
        private GameObject _host;
        private GameObject _eventSystem;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDHomePillar_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            StoryOverlayPresenter.ResetTestHooks();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None))
                if (go != null && go.name == "StoryOverlayHost") Object.Destroy(go);
            CampaignMapPresenter.CleanupStaleMetagameCanvases();
            if (_host != null) Object.Destroy(_host);
            if (_eventSystem != null) Object.Destroy(_eventSystem);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private IEnumerator OpenHome()
        {
            if (EventSystem.current == null) _eventSystem = new GameObject("HomePillarES", typeof(EventSystem));
            SaveManager.Load();
            SaveManager.SaveData.totalMatches = 1;
            _host = new GameObject("HomePillarHost");
            _host.AddComponent<HomePagePresenter>().BuildHomePageUIForTests();
            yield return null;
            Canvas.ForceUpdateCanvases();
            yield return null;
        }

        private static GameObject HomeCanvas() => GameObject.Find("HomePageCanvas");

        private static void Tap(string buttonName)
        {
            Button b = HomeCanvas().GetComponentsInChildren<Button>(true).First(x => x.name == buttonName);
            b.onClick.Invoke();
        }

        private static IEnumerator WaitFor(System.Func<bool> done, float timeoutSeconds = 4f)
        {
            float waited = 0f;
            while (!done() && waited < timeoutSeconds) { waited += Time.unscaledDeltaTime; yield return null; }
        }

        [UnityTest]
        public IEnumerator EmpirePillar_OpensEmpire_AndHidesHome()
        {
            yield return OpenHome();
            GameObject home = HomeCanvas();
            Tap(HomePrimaryLayout.PillarNames[1]);
            yield return null;
            Assert.IsNotNull(GameObject.Find("EmpireCanvas"), "The Empire pillar opens Empire directly.");
            Assert.IsFalse(home.activeSelf, "Home is hidden while Empire is open.");
        }

        [UnityTest]
        public IEnumerator GuildPillar_OpensGuildHallEntry_Directly()
        {
            yield return OpenHome();
            Tap(HomePrimaryLayout.PillarNames[2]);
            yield return null;
            Assert.IsNotNull(GameObject.Find(GuildHallEntryPresenter.CanvasName), "The Guild pillar opens Guild Hall entry directly.");
        }

        [UnityTest]
        public IEnumerator WorldMapPillar_OpensWorldMap_AndBackReturnsHome_NotEmpire()
        {
            yield return OpenHome();
            GameObject home = HomeCanvas();
            Tap(HomePrimaryLayout.PillarNames[3]);
            yield return null;
            var frontier = _host.GetComponent<Cc10FrontierPresenter>();
            Assert.IsNotNull(frontier, "The World Map pillar opens the World Map directly.");

            frontier.Root.Find("Btn_Back").GetComponent<Button>().onClick.Invoke();
            yield return null;
            yield return null;

            Assert.IsTrue(home.activeSelf, "Back from a World Map opened on Home returns to Home.");
            Assert.IsNull(GameObject.Find("EmpireCanvas"), "No Empire shell is left behind.");
            Assert.IsNull(GameObject.Find("Cc10FrontierCanvas"), "No stale World Map canvas after Back.");
        }

        [UnityTest]
        public IEnumerator MemoryExpeditionPopup_BlocksEmpireInput_UntilBack()
        {
            yield return OpenHome();
            Tap(HomePrimaryLayout.PillarNames[1]);
            yield return null;
            EmpirePresenter empire = _host.GetComponent<EmpirePresenter>();
            Assert.IsFalse(empire.EmpireInputBlockedForTests);

            MemoryExpeditionPresenter memory = empire.OpenMemoryExpeditionForTests();
            yield return null;
            Assert.IsTrue(empire.EmpireInputBlockedForTests, "Empire cannot be tapped through the Memory Expedition popup.");

            GameObject.Find("MemoryExpeditionCanvas")?.GetComponentsInChildren<Button>(true).First(b => b.name == "Btn_Back").onClick.Invoke();
            yield return null;
            Assert.IsFalse(empire.EmpireInputBlockedForTests, "Back restores Empire input.");
        }

        [UnityTest]
        public IEnumerator SpellLoadout_OpenedFromAvatar_BackReturnsToAvatar_NotHome()
        {
            yield return OpenHome();
            GameObject home = HomeCanvas();
            var homePresenter = _host.GetComponent<HomePagePresenter>();
            homePresenter.OpenAvatarForTests();
            yield return null;
            GameObject.Find("AvatarCanvas").GetComponentsInChildren<Button>(true).First(b => b.name == "Btn_SpellLoadout").onClick.Invoke();
            yield return WaitFor(() => GameObject.Find("SpellLoadoutPickerCanvas") != null);
            GameObject picker = GameObject.Find("SpellLoadoutPickerCanvas");
            Assert.IsNotNull(picker, "Spell Loadout opens from Avatar.");
            picker.GetComponentsInChildren<Button>(true).First(b => b.name == "Btn_Back").onClick.Invoke();
            yield return WaitFor(() => GameObject.Find("AvatarCanvas") != null);
            Assert.IsNotNull(GameObject.Find("AvatarCanvas"), "Back returns to Avatar, the opener.");
            Assert.IsFalse(home.activeSelf, "Home stays hidden behind Avatar.");
            Assert.IsNull(GameObject.Find("SpellLoadoutPickerCanvas"), "No duplicate picker canvas.");
        }

        [UnityTest]
        public IEnumerator FreshPlayer_CampaignPillar_StartsTheOpeningStoryOnce_ThroughTheHandoffAdapter()
        {
            if (EventSystem.current == null) _eventSystem = new GameObject("HomePillarES", typeof(EventSystem));
            SaveManager.Load();
            SaveManager.SaveData.totalMatches = 0; // a fresh player: onboarding incomplete
            _host = new GameObject("HomePillarHost");
            var home = _host.AddComponent<HomePagePresenter>();
            home.BuildHomePageUIForTests();
            yield return null;

            Tap(HomePrimaryLayout.PillarNames[0]);
            Tap(HomePrimaryLayout.PillarNames[0]); // a second tap while the Story plays is ignored
            yield return null;

            Assert.AreEqual(1, GameObject.FindObjectsByType<GameObject>(FindObjectsSortMode.None).Count(g => g.name == "StoryOverlayHost"),
                "Exactly one opening Story is on screen.");
            Assert.IsNotNull(home.TutorialHandoffAdapterForTests, "The Story hands off through the one StoryGameplayHandoffAdapter.");
            Assert.IsFalse(home.TutorialHandoffAdapterForTests.CompletionAcceptedForTests, "Not completed until the Story completes.");
            Assert.IsNull(GameObject.Find("CampaignMapCanvas"), "Campaign opens only after the Story hands off.");
        }

        [UnityTest]
        public IEnumerator CompletedPlayer_CampaignPillar_OpensCampaignDirectly_NeverReplaysTheOpening()
        {
            yield return OpenHome(); // OpenHome marks a returning player: totalMatches = 1
            var home = _host.GetComponent<HomePagePresenter>();

            Tap(HomePrimaryLayout.PillarNames[0]);
            yield return null;

            Assert.IsNotNull(GameObject.Find("CampaignMapCanvas"), "A completed/resumed player goes straight to the Campaign map.");
            Assert.IsNull(GameObject.Find("StoryOverlayHost"), "The completed opening is never replayed on resume.");
            Assert.IsNull(home.TutorialHandoffAdapterForTests, "No handoff adapter is created for a completed route.");
            Assert.IsFalse(home.TutorialStoryPendingForTests);
        }

    }
}
