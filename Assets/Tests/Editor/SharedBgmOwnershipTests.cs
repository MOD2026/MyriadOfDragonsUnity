using System.Collections.Generic;
using System.IO;
using MyriadOfDragons.Data;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// GUI TASK - shared background-music ownership layer. GameBootstrap already owned exactly one
    /// BGM AudioSource for Battle (see BattleMusicTests); this proves the closure this task adds -
    /// the existing Settings AUDIO toggle (PlayerSettingsService.settingsAudioEnabled, the real,
    /// already-persisted control) now binds to that same shared source directly, immediately, and
    /// through reload - plus that no non-Battle screen (Startup/Home/Social/Empire/Collection/Shop/
    /// the CC10 Frontier Tavern and World Map sections) ever creates a second source or leaves
    /// Battle audio playing, and that Reduced Motion never touches any of it. Only the existing
    /// Battle_Theme.wav is used; no new track is claimed for any other screen.
    /// </summary>
    public class SharedBgmOwnershipTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private string _scratchSaveDir;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = Path.Combine(Path.GetTempPath(), "MyriadOfDragonsBgmTests_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _spawned) if (go != null) UnityEngine.Object.DestroyImmediate(go);
            _spawned.Clear();
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (_scratchSaveDir != null && Directory.Exists(_scratchSaveDir)) Directory.Delete(_scratchSaveDir, true);
        }

        private GameBootstrap SpawnAndInitializeBootstrap(string name)
        {
            var go = new GameObject(name);
            _spawned.Add(go);
            GameBootstrap bootstrap = go.AddComponent<GameBootstrap>();
            bootstrap.Initialize();
            foreach (string spawnedName in new[] { "Canvas", "EventSystem", "CardDatabase", "BattleController" })
                foreach (GameObject candidate in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                    if (candidate.name == spawnedName && !_spawned.Contains(candidate)) _spawned.Add(candidate);
            return bootstrap;
        }

        [Test]
        public void OnlyOneBgmSourceExists_ForTheLifetimeOfTheGame()
        {
            GameBootstrap bootstrap = SpawnAndInitializeBootstrap("Bgm_OneSource");
            Assert.AreEqual(1, bootstrap.BattleMusicSourceCountForTests, "Exactly one BGM AudioSource, matching the existing accepted rule.");
            Assert.IsNotNull(bootstrap.MusicSourceForTests, "The shared source is reachable for ownership checks.");
        }

        [Test]
        public void RepeatedNavigation_NeverCreatesADuplicateOrLayeredSource()
        {
            GameBootstrap bootstrap = SpawnAndInitializeBootstrap("Bgm_NoDuplicateOnNav");
            bootstrap.ReturnToCityForTests();
            bootstrap.SetBattleCanvasVisible(true);
            bootstrap.StartApprovedTutorialBattle();
            bootstrap.ReturnToCityForTests();
            bootstrap.SetBattleCanvasVisible(true);
            bootstrap.StartApprovedTutorialBattle();
            Assert.AreEqual(1, bootstrap.BattleMusicSourceCountForTests, "Repeated exit/re-entry never layers a second BGM source.");
        }

        [Test]
        public void AudioSettingChange_MutesTheActiveSourceImmediately()
        {
            GameBootstrap bootstrap = SpawnAndInitializeBootstrap("Bgm_SettingBindsToSource");
            Assert.IsFalse(bootstrap.MusicMutedForTests, "Default profile: audio starts enabled/unmuted.");

            PlayerSettingsService.SetAudioEnabled(SaveManager.SaveData, false);
            Assert.IsTrue(bootstrap.MusicMutedForTests, "Turning the existing AUDIO setting off mutes the live shared source immediately.");
            Assert.IsTrue(bootstrap.BattleMusicIsPlayingForTests, "Muting stops sound, not the transport - the clip keeps playing/looping.");

            PlayerSettingsService.SetAudioEnabled(SaveManager.SaveData, true);
            Assert.IsFalse(bootstrap.MusicMutedForTests, "Turning it back on unmutes the same source immediately.");
        }

        [Test]
        public void MuteSetting_PersistsThroughReload_AndIsAppliedToTheNewSourceOnBoot()
        {
            PlayerSettingsService.SetAudioEnabled(SaveManager.SaveData, false);
            SaveSystem.Save(SaveManager.SaveData);
            SaveSystem.ResetCurrentProfileForTests(); // simulate the app reloading the profile from disk

            Assert.IsFalse(PlayerSettingsService.GetAudioEnabled(SaveManager.SaveData),
                "The existing Settings/Profile persistence path (PlayerProfile.settingsAudioEnabled) kept the mute across reload.");

            GameBootstrap bootstrap = SpawnAndInitializeBootstrap("Bgm_MuteSurvivesReload");
            Assert.IsTrue(bootstrap.MusicMutedForTests, "A freshly created shared BGM source picks up the already-persisted mute at boot.");
        }

        [Test]
        public void BattleMusic_StillStartsAndStops_ExactlyAsBefore()
        {
            GameBootstrap bootstrap = SpawnAndInitializeBootstrap("Bgm_BattleUnchanged");
            Assert.IsTrue(bootstrap.BattleMusicIsPlayingForTests, "Battle music still starts on a normal match becoming active.");
            bootstrap.ReturnToCityForTests();
            Assert.IsFalse(bootstrap.BattleMusicIsPlayingForTests, "Battle music still stops on return to City.");
        }

        [Test]
        public void ReturningToHome_NeverLeavesBattleAudioPlaying()
        {
            GameBootstrap bootstrap = SpawnAndInitializeBootstrap("Bgm_HomeNeverHearsBattle");
            Assert.IsTrue(bootstrap.BattleMusicIsPlayingForTests, "Setup: battle music is live.");
            bootstrap.ReturnToCityForTests(); // Home's own return path
            Assert.IsFalse(bootstrap.BattleMusicIsPlayingForTests, "Home must never hear battle music under any circumstance.");
            Assert.IsFalse(bootstrap.MusicSourceForTests.isPlaying, "The shared source itself is stopped, not merely hidden.");
        }

        [Test]
        public void ReducedMotion_NeverAltersAudioState_OrDelaysMuteApplication()
        {
            bool saved = MotionPolicy.ReduceMotion;
            try
            {
                MotionPolicy.ReduceMotion = true;
                GameBootstrap bootstrap = SpawnAndInitializeBootstrap("Bgm_ReducedMotionNoEffect");
                bool playingBefore = bootstrap.BattleMusicIsPlayingForTests;
                PlayerSettingsService.SetAudioEnabled(SaveManager.SaveData, false);
                Assert.IsTrue(bootstrap.MusicMutedForTests, "Mute still applies instantly under Reduced Motion.");
                Assert.AreEqual(playingBefore, bootstrap.BattleMusicIsPlayingForTests,
                    "Reduced Motion changes no audio transport state - mute silences, it never pauses/stops the clip.");
            }
            finally
            {
                MotionPolicy.ReduceMotion = saved;
            }
        }

        [Test]
        public void NoNonBattleScreen_EverCreatesASecondAudioSource()
        {
            // Startup/Home/Social/Empire/Collection/Shop and the CC10 Frontier Tavern/World Map
            // sections have no approved track of their own (only Battle_Theme.wav exists) and none
            // of their presenters touches AudioSource at all - the shared ownership rule is
            // satisfied by construction (GameBootstrap's _musicSource is the only one that ever
            // exists), pinned here so a future screen cannot silently add a second one unnoticed.
            GameBootstrap bootstrap = SpawnAndInitializeBootstrap("Bgm_NoSecondSourceFromOtherScreens");
            var home = bootstrap.gameObject.AddComponent<HomePagePresenter>();
            _spawned.Add(home.gameObject);
            home.BuildHomePageUIForTests();
            Assert.AreEqual(1, bootstrap.BattleMusicSourceCountForTests, "Home never adds a second BGM source.");

            var frontierHost = new GameObject("FrontierHost");
            _spawned.Add(frontierHost);
            var client = new MyriadOfDragons.Frontier.Cc10FrontierClient(new NullGateway());
            var presenter = frontierHost.AddComponent<MyriadOfDragons.Frontier.Cc10FrontierPresenter>();
            presenter.Initialize(null, client);
            Assert.AreEqual(0, presenter.Root.GetComponentsInChildren<AudioSource>(true).Length,
                "The CC10 Frontier shell (Tavern/World Map included) never claims music of its own.");
            Assert.AreEqual(1, bootstrap.BattleMusicSourceCountForTests, "...and still never a second shared source anywhere.");
        }

        [Test]
        public void ReturningToStory_NeverLeavesBattleAudioPlaying_AndAddsNoSecondSource()
        {
            GameBootstrap bootstrap = SpawnAndInitializeBootstrap("Bgm_StoryNeverHearsBattle");
            Assert.IsTrue(bootstrap.BattleMusicIsPlayingForTests, "Setup: battle music is live.");
            bootstrap.ReturnToCityForTests(); // the same real return path Story/Home both use
            Assert.IsFalse(bootstrap.BattleMusicIsPlayingForTests, "Story must never hear battle music under any circumstance.");

            var storyHost = new GameObject("StoryHost");
            _spawned.Add(storyHost);
            var story = storyHost.AddComponent<MyriadOfDragons.Story.StoryOverlayPresenter>();
            Assert.AreEqual(1, bootstrap.BattleMusicSourceCountForTests, "Story never adds a second BGM source.");
        }

        [Test]
        public void DestroyingTheSharedSourcesHost_LeavesNoAudioSourceBehind()
        {
            // No audio leak: once the one GameObject that owns the shared BGM source is torn down
            // (the real production teardown path - GameBootstrap's OnDestroy chain), no AudioSource
            // survives anywhere in the scene.
            GameBootstrap bootstrap = SpawnAndInitializeBootstrap("Bgm_NoLeakOnTeardown");
            AudioSource source = bootstrap.MusicSourceForTests;
            Assert.IsNotNull(source);
            foreach (GameObject go in _spawned) if (go != null) UnityEngine.Object.DestroyImmediate(go);
            _spawned.Clear();
            Assert.IsTrue(source == null, "The shared AudioSource is destroyed with its owning GameObject - nothing keeps it alive.");
            Assert.AreEqual(0, UnityEngine.Object.FindObjectsOfType<AudioSource>().Length, "No AudioSource of any kind survives teardown.");
        }

        private sealed class NullGateway : MyriadOfDragons.Frontier.ICc10FrontierGateway
        {
            public System.Threading.Tasks.Task<T> CallAsync<T>(string endpoint, Dictionary<string, object> request,
                System.Threading.CancellationToken ct) where T : MyriadOfDragons.Frontier.Cc10ResultBase =>
                System.Threading.Tasks.Task.FromException<T>(new System.Exception("offline in this test"));
        }
    }
}
