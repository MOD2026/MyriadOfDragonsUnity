using System;
using System.IO;
using MyriadOfDragons.Data;
using MyriadOfDragons.Save;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MyriadOfDragons.Tests
{
    /// <summary>
    /// Block I — proves Option C weekly Permit claim is wired through real Home build
    /// (BuildHomePageUIForTests), not only the static helper.
    /// </summary>
    public class HomeWeeklyPermitClaimTests
    {
        private GameObject _spawned;
        private string _scratchSaveDir;

        [SetUp]
        public void SetUp()
        {
            _scratchSaveDir = Path.Combine(Path.GetTempPath(),
                "MyriadOfDragonsHomeWeeklyPermit_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_scratchSaveDir);
            SaveSystem.OverrideRootDirectoryForTests(_scratchSaveDir);
            SaveSystem.ResetCurrentProfileForTests();
        }

        [TearDown]
        public void TearDown()
        {
            if (_spawned != null) UnityEngine.Object.DestroyImmediate(_spawned);
            _spawned = null;
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (_scratchSaveDir != null && Directory.Exists(_scratchSaveDir))
            {
                try { Directory.Delete(_scratchSaveDir, true); }
                catch (IOException) { }
            }
        }

        [Test]
        public void HomeNoLongerBuildsAWeeklyPermitFeedCard_TheQuestsRailOpensTheQuestsScreen_WithNoPermitEntry()
        {
            HomePagePresenter home = SpawnHome();
            home.BuildHomePageUIForTests();
            GameObject canvas = home.HomeCanvasObjectForTests;
            Assert.IsNull(canvas.transform.Find("ContentPanel/HomeFeedCanvas"), "the feed (and its WEEKLY PERMIT card) is retired");

            Button quests = canvas.transform.Find("ActionRail/HomeRail_Quests")?.GetComponent<Button>();
            Assert.NotNull(quests, "the Quests rail entry exists on Home");
            quests.onClick.Invoke();
            // MT-194: MS-30 split the tabbed Quests/Events hub into two destinations and MS-60 removed the PERMIT entry from Quests (the weekly claim is the EVOLUTION PERMIT panel in Supplies),
            // so the rail opens the Daily Login + Quests screen and that screen carries no Permit button.
            GameObject quest = GameObject.Find(MyriadOfDragons.UI.DailyLoginQuestsPresenter.CanvasName);
            Assert.NotNull(quest, "Quests opens the Daily Login + Quests screen");
            Assert.IsNull(quest.transform.Find("Btn_Permit"), "no PERMIT entry on the Quests screen (MS-60)");
            Assert.IsNull(GameObject.Find("QuestsEventsHub"), "the tabbed hub is gone (MS-30)");
            UnityEngine.Object.DestroyImmediate(quest);
        }

        [Test]
        public void BuildHome_AutoClaimOnOpen_AdvancesBalanceAndWeekKey()
        {
            PlayerProfile profile = SaveManager.SaveData;
            CollectionSchemaMigration.Apply(profile);
            Assert.AreEqual(0, profile.ascensionPermitBalance);
            Assert.AreEqual(string.Empty, profile.ascensionPermitWeekKey);

            HomePagePresenter home = SpawnHome();
            home.BuildHomePageUIForTests();

#if MOD_DEMO_DATA
            Assert.AreEqual(CollectionSchemaRules.AscensionPermitsPerTrustedWeek, profile.ascensionPermitBalance,
                "TryAutoClaimWeeklyPermitsOnHomeOpen must run through BuildHomePageUI.");
            Assert.AreEqual(CollectionAscensionPermits.ManualTrustedWeekKey, profile.ascensionPermitWeekKey);
            Assert.AreEqual(CollectionSchemaRules.AscensionPermitsPerTrustedWeek, profile.ascensionPermitsEarnedThisWeek);
#else
            Assert.AreEqual(0, profile.ascensionPermitBalance, "Real builds fail closed until server time is connected.");
            Assert.AreEqual(string.Empty, profile.ascensionPermitWeekKey);
            Assert.AreEqual(0, profile.ascensionPermitsEarnedThisWeek);
#endif
        }

        [Test]
        public void SecondBuildHome_DoesNotDoubleGrant_Idempotent()
        {
            PlayerProfile profile = SaveManager.SaveData;
            CollectionSchemaMigration.Apply(profile);

            HomePagePresenter home = SpawnHome();
            home.BuildHomePageUIForTests();
#if MOD_DEMO_DATA
            Assert.AreEqual(4, profile.ascensionPermitBalance);
#else
            Assert.AreEqual(0, profile.ascensionPermitBalance);
#endif

            home.BuildHomePageUIForTests();

#if MOD_DEMO_DATA
            Assert.AreEqual(4, profile.ascensionPermitBalance,
                "Second BuildHomePageUI must not grant another weekly allotment.");
            Assert.AreEqual(4, profile.ascensionPermitsEarnedThisWeek);
            Assert.AreEqual(CollectionAscensionPermits.ManualTrustedWeekKey, profile.ascensionPermitWeekKey);
#else
            Assert.AreEqual(0, profile.ascensionPermitBalance);
            Assert.AreEqual(0, profile.ascensionPermitsEarnedThisWeek);
            Assert.AreEqual(string.Empty, profile.ascensionPermitWeekKey);
#endif
        }

        [Test]
        public void BuildHome_WhenHoardFull_NeverOverflowsTheCap()
        {
            PlayerProfile profile = SaveManager.SaveData;
            CollectionSchemaMigration.Apply(profile);
            profile.ascensionPermitBalance = CollectionSchemaRules.AscensionPermitHoardCap;

            HomePagePresenter home = SpawnHome();
            home.BuildHomePageUIForTests();
            home.BuildHomePageUIForTests();

            Assert.AreEqual(CollectionSchemaRules.AscensionPermitHoardCap, profile.ascensionPermitBalance,
                "Home open at the hoard cap must not overflow the cap.");
        }

        private HomePagePresenter SpawnHome()
        {
            _spawned = new GameObject("HomeWeeklyPermitHarness");
            return _spawned.AddComponent<HomePagePresenter>();
        }
    }
}
