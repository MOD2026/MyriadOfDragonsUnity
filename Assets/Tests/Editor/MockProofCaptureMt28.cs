using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-28 capture: Home in each shipped language (artifacts/mock_home_lang_*_work); the stub tables are empty so each reads in English by per-key fallback.</summary>
    public partial class MockProofCapture
    {
        [Test]
        public void CaptureMt28HomeLanguages()
        {
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
            try
            {
                foreach (string code in StringTable.Supported)
                {
                    StringTable.SetLanguage(code);
                    var home = Host("MockHomeLang_" + code).AddComponent<HomePagePresenter>();
                    home.BuildHomePageUIForTests(); home.RedirectHomeHubForTests();
                    Capture("home_lang_" + code, GameObject.Find("EmpireCanvas"));
                }
            }
            finally { StringTable.Clear(); MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null); }
        }
    
        [Test]
        public void CaptureMt29GuildStore()
        {
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
            try
            {
                var world = MyriadOfDragons.Realm.GuildServices.SeedReviewWorld(new MyriadOfDragons.Realm.FakeGuildWorld());
                var gw = new MyriadOfDragons.Realm.FakeGuildGateway(world, MyriadOfDragons.Realm.GuildServices.ReviewAccount);
                var g = Host("MockGuildStore").AddComponent<GuildSocialActionsPresenter>();
                g.Initialize(null, gw, new MyriadOfDragons.Save.PlayerProfile { gold = 1200 }, new MyriadOfDragons.Realm.MemoryDonationReceiptStore());
                Capture("guild_hall_store", g.CanvasObjectForTests);
                g.OpenStoreForTests();
                Capture("guild_store", g.StoreForTests.CanvasObjectForTests);
                g.StoreForTests.BuyForTests("gold_bundle");
                Capture("guild_store_claimed", g.StoreForTests.CanvasObjectForTests);
            }
            finally { MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null); }
        }
    
        [Test]
        public void CaptureMt31FirstRun()
        {
            string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "MyriadOfDragonsFirstRunCap_" + System.Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(dir);
            SaveSystem.OverrideRootDirectoryForTests(dir); SaveSystem.ResetCurrentProfileForTests();
            MyriadOfDragons.Account.ConsentStore.OverridePathForTests(System.IO.Path.Combine(dir, "consent.json"));
            StartupConsent.ClearForTests(); AgeGate.ClearForTests();
            try
            {
                var host = Host("MockFirstRun");
                var consent = ConsentPresenter.Show(host, () => { }, false, "DE");
                Capture("firstrun_consent", consent.CanvasObjectForTests);
                Object.DestroyImmediate(consent.CanvasObjectForTests);
                var age = LoginCreateAccountPresenter.Show(host, (m, y) => { }, () => { });
                Capture("firstrun_age", age.CanvasObjectForTests);
                Object.DestroyImmediate(age.CanvasObjectForTests);
                var landing = host.AddComponent<StartupSoftLandingPresenter>(); landing.Initialize();
                Capture("firstrun_landing", landing.CanvasObjectForTests);
                landing.PressContinueForTests();
                var home = host.GetComponent<HomePagePresenter>();
                home.StartTutorialForTests();
                var story = MyriadOfDragons.Story.StoryOverlayPresenter.CreateForTests(MyriadOfDragons.Story.StoryDatabase.GetSequence(HomePagePresenter.TutorialOpeningStoryId), () => { });
                Capture("firstrun_tutorial", story.CanvasObjectForTests);
            }
            finally
            {
                MyriadOfDragons.Account.ConsentStore.OverridePathForTests(null); StartupConsent.ClearForTests(); AgeGate.ClearForTests();
                SaveSystem.ClearRootDirectoryOverride(); SaveSystem.ResetCurrentProfileForTests();
                try { System.IO.Directory.Delete(dir, true); } catch (System.Exception) { }
            }
        }
    
        private sealed class OfflineMailGateway : MyriadOfDragons.Frontier.IMailGateway
        {
            public System.Threading.Tasks.Task<T> CallAsync<T>(string endpoint, System.Collections.Generic.Dictionary<string, object> request, System.Threading.CancellationToken ct) where T : MyriadOfDragons.Frontier.MailResult
                => System.Threading.Tasks.Task.FromResult<T>(null);
        }

        [Test]
        public void CaptureMt31OfflineStates()
        {
            MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(true);
            try
            {
                var world = MyriadOfDragons.Realm.GuildServices.SeedReviewWorld(new MyriadOfDragons.Realm.FakeGuildWorld());
                var gw = new MyriadOfDragons.Realm.FakeGuildGateway(world, MyriadOfDragons.Realm.GuildServices.ReviewAccount) { Fail = MyriadOfDragons.Realm.RealmCode.Offline };
                var g = Host("MockGuildOffline").AddComponent<GuildSocialActionsPresenter>();
                g.Initialize(null, gw, new PlayerProfile(), new MyriadOfDragons.Realm.MemoryDonationReceiptStore());
                Capture("offline_guild", g.CanvasObjectForTests);
                var m = Host("MockMailOffline").AddComponent<MailInboxPresenter>();
                m.Initialize(null, new MyriadOfDragons.Frontier.MailClient(new OfflineMailGateway()));
                Capture("offline_mail", m.CanvasObjectForTests);
            }
            finally { MyriadOfDragons.Metagame.ReviewBuild.SetOverrideForTests(null); }
        }
    }
}
