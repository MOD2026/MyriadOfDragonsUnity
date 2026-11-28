using System.IO;
using System.Linq;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.Save;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-117: a language picked in Settings survives a restart. For every language the picker offers: choose it as Settings does, save the profile, drop everything in memory, load the profile again, run the launch language
    /// selection with the saved code, and the game starts in that language.</summary>
    public class LanguagePersistenceTests
    {
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "MoDLangPersist_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveSystem.OverrideRootDirectoryForTests(_dir);
            SaveSystem.ResetCurrentProfileForTests();
            // MT-189: the closed-test config offers only en,ms,zh-Hans (offered_languages). This test is about persistence for every language the engine can offer, so it uses the full picker (empty allowlist), as LocalisationTablesTests does.
            ReleaseFlags.Snapshot flags = ReleaseFlags.Parse(Resources.Load<TextAsset>(ReleaseFlags.ConfigResource).text);
            flags.offered_languages = string.Empty;
            ReleaseFlags.SetSnapshotForTests(flags);
            StringTable.Clear();
            StringTable.ClearLanguageChosenForTests();
            StringTable.SetDeviceCodeForTests("en");
        }

        [TearDown]
        public void TearDown()
        {
            StringTable.Clear();
            StringTable.ClearLanguageChosenForTests();
            StringTable.SetDeviceCodeForTests(null);
            ReleaseFlags.SetSnapshotForTests(null);
            SaveSystem.ClearRootDirectoryOverride();
            SaveSystem.ResetCurrentProfileForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        [Test]
        public void EveryOfferedLanguage_IsStillTheLanguageAfterARestart()
        {
            string[] codes = StringTable.Choices.Select(c => c[0]).ToArray();
            Assert.GreaterOrEqual(codes.Length, 12, "twelve or more languages are offered: " + string.Join(", ", codes));
            var english = StringTable.Parse(Resources.Load<TextAsset>("Localization/en").text);

            foreach (string code in codes)
            {
                var profile = new PlayerProfile { playerName = "Persist" };
                StringTable.SetLanguage(code);                                       // what the Settings chip does
                PlayerSettingsService.SetPreferredLanguageCode(profile, code);
                Assert.IsTrue(SaveSystem.Save(profile), code);

                StringTable.Clear();                                                 // the restart: nothing in memory
                SaveSystem.ResetCurrentProfileForTests();
                PlayerProfile reloaded = SaveSystem.LoadOrCreate();
                Assert.AreEqual(code, reloaded.preferredLanguageCode, code + " was saved as itself");

                Assert.AreEqual(code, StringTable.InitializeForLaunch(reloaded.preferredLanguageCode), code + " is the launch language");
                Assert.AreEqual(code, StringTable.Current);
                if (code != "en")
                {
                    const string probe = "settings.chat_language_sub";      // a long sentence every table translates
                    Assert.AreNotEqual(english[probe], StringTable.T(probe, english[probe]), code + " reads translated text after the restart (" + probe + ")");
                }
            }
        }
    }
}
