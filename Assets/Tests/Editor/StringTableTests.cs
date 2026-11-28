using NUnit.Framework;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.UI;

namespace MyriadOfDragons.Tests
{
    public class StringTableTests
    {
        [SetUp]
        public void OfferEveryLanguage()
        {
            // MT-200: these tests register their own fr/de tables, and the shipped allowlist (ms, zh-Hans) would refuse them; an empty allowlist offers every language, so what is tested is the fallback order
            ReleaseFlags.Snapshot s = ReleaseFlags.Parse(UnityEngine.Resources.Load<UnityEngine.TextAsset>(ReleaseFlags.ConfigResource).text);
            s.offered_languages = string.Empty;
            ReleaseFlags.SetSnapshotForTests(s);
        }

        [TearDown] public void Reset() { StringTable.Clear(); ReleaseFlags.SetSnapshotForTests(null); }

        [Test]
        public void AMissingKeyFallsBackToEnglish_ThenToTheCallSitesText_ThenToTheId()
        {
            StringTable.Register("en", StringTable.Parse("{\"entries\":[{\"k\":\"a\",\"v\":\"Alpha\"}]}"));
            StringTable.Register("fr", StringTable.Parse("{\"entries\":[{\"k\":\"b\",\"v\":\"Bravo FR\"}]}"));
            StringTable.SetLanguage("fr");
            Assert.AreEqual("Alpha", StringTable.T("a", "x"), "the French table lacks a: English answers");
            Assert.AreEqual("Bravo FR", StringTable.T("b", "x"));
            Assert.AreEqual("call site", StringTable.T("c", "call site"));
            Assert.AreEqual("c", StringTable.T("c"));
        }

        [Test]
        public void Pick_UsesTheSavedLanguageThenTheDeviceThenEnglish()
        {
            StringTable.Register("fr", StringTable.Parse("{\"entries\":[]}"));
            StringTable.Register("de", StringTable.Parse("{\"entries\":[]}"));
            Assert.AreEqual("fr", StringTable.Pick("fr", "de"));
            Assert.AreEqual("de", StringTable.Pick("xx", "de"));
            Assert.AreEqual("en", StringTable.Pick("xx", "yy"));
        }

        [Test]
        public void ClosedTestNoticeEnglishCopyIsByteIdentical()
        {
            StringTable.Register("en", StringTable.Parse("{\"entries\":[{\"k\":\"closedtest.data_tag\",\"v\":\"CLOSED TEST DATA\"},{\"k\":\"closedtest.no_backup_short\",\"v\":\"Saves on this device only. No cloud backup; reinstalling or clearing data erases it.\"},{\"k\":\"closedtest.no_backup_long\",\"v\":\"Progress saves on this device only. There is no cloud backup. Reinstalling or clearing app data erases it.\"},{\"k\":\"closedtest.language_hint\",\"v\":\"Language: Settings > Language\"}]}"));
            StringTable.SetLanguage("en");
            Assert.AreEqual("CLOSED TEST DATA", StringTable.T("closedtest.data_tag", "CLOSED TEST DATA"));
            Assert.AreEqual("Saves on this device only. No cloud backup; reinstalling or clearing data erases it.", StringTable.T("closedtest.no_backup_short", "Saves on this device only. No cloud backup; reinstalling or clearing data erases it."));
            Assert.AreEqual("Progress saves on this device only. There is no cloud backup. Reinstalling or clearing app data erases it.", StringTable.T("closedtest.no_backup_long", "Progress saves on this device only. There is no cloud backup. Reinstalling or clearing app data erases it."));
            Assert.AreEqual("Language: Settings > Language", StringTable.T("closedtest.language_hint", "Language: Settings > Language"));
        }
    }
}
