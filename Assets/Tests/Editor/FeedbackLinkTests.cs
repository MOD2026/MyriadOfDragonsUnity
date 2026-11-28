using System.Linq;
using MyriadOfDragons.Metagame;
using MyriadOfDragons.UI;
using NUnit.Framework;
using UnityEngine;

namespace MyriadOfDragons.Tests
{
    /// <summary>MT-100: the feedback link builds the form URL from plain facts, hides itself when no URL is configured, carries no personal data, and has its two labels in all seven tables.</summary>
    public class FeedbackLinkTests
    {
        [Test]
        public void ExternalLink_DefaultOfflinePath_UsesSharedToastKey_AndOnlineDoesNot()
        {
            string key = null;
            ExternalLink.DefaultToastForTests = value => key = value;
            try
            {
                Assert.IsFalse(ExternalLink.Open("https://example.invalid", () => ApplicationNetworkReachability.NotReachable));
                Assert.AreEqual("link.offline", key);
                key = null;
                Assert.IsTrue(ExternalLink.Open("https://example.invalid", () => ApplicationNetworkReachability.ReachableViaLocalAreaNetwork, _ => { }));
                Assert.IsNull(key);
            }
            finally { ExternalLink.DefaultToastForTests = null; }
        }
        private static FeedbackLink.Facts Sample() => new FeedbackLink.Facts { AppVersion = "0.1.0", Device = "Pixel 8", Os = "Android OS 15 / API-35", Language = "pt-BR", PlayerHash = FeedbackLink.HashPlayerId("player-123") };

        [Test]
        public void ExternalLink_OfflineShowsToastAndNeverOpens_OnlineOpens()
        {
            int opens = 0; string toast = null;
            Assert.IsFalse(ExternalLink.Open("https://example.invalid", () => ApplicationNetworkReachability.NotReachable, _ => opens++, s => toast = s));
            Assert.AreEqual(0, opens); Assert.AreEqual(StringTable.T("link.offline", "No internet connection. Please try again later."), toast);
            Assert.IsTrue(ExternalLink.Open("https://example.invalid", () => ApplicationNetworkReachability.ReachableViaLocalAreaNetwork, _ => opens++, s => toast = s));
            Assert.AreEqual(1, opens);
        }

        [Test]
        public void TheUrlGainsTheFiveFacts_AsEscapedQueryParameters()
        {
            string url = FeedbackLink.Build("https://forms.example.com/f/abc", Sample());
            StringAssert.StartsWith("https://forms.example.com/f/abc?", url);
            StringAssert.Contains("app=0.1.0", url);
            StringAssert.Contains("device=Pixel%208", url);
            StringAssert.Contains("os=Android%20OS%2015%20%2F%20API-35", url);
            StringAssert.Contains("lang=pt-BR", url);
            StringAssert.Contains("player=" + Sample().PlayerHash, url);
        }

        [Test]
        public void AnExistingQueryIsKept_AndExtendedWithAnAmpersand()
        {
            string url = FeedbackLink.Build("https://forms.example.com/f/abc?usp=pp_url", Sample());
            StringAssert.StartsWith("https://forms.example.com/f/abc?usp=pp_url&app=", url);
        }

        [Test]
        public void AnEmptyOrInvalidUrl_HidesTheButton_AndBuildsNothing()
        {
            foreach (string bad in new[] { null, string.Empty, "  ", "not a url", "ftp://x.example.com", "javascript:alert(1)" })
            {
                Assert.IsFalse(FeedbackLink.Available(bad), "'" + bad + "'");
                Assert.AreEqual(string.Empty, FeedbackLink.Build(bad, Sample()));
            }
            Assert.IsTrue(FeedbackLink.Available("https://forms.example.com/f/abc"));
        }

        [Test]
        public void TheConfigText_YieldsItsUrl_OrNothing()
        {
            Assert.AreEqual("https://forms.example.com/f/abc", FeedbackLink.UrlFromJson("{\"url\":\"https://forms.example.com/f/abc\"}"));
            Assert.AreEqual(string.Empty, FeedbackLink.UrlFromJson("{\"url\":\"\"}"));
            Assert.AreEqual(string.Empty, FeedbackLink.UrlFromJson("{ not json"));
            Assert.AreEqual(string.Empty, FeedbackLink.UrlFromJson(null));
        }

        [Test]
        public void TheShippedConfig_HoldsTheTesterForm_SoTheButtonShows()
        {
            TextAsset asset = Resources.Load<TextAsset>(FeedbackLink.ConfigResource);
            Assert.IsNotNull(asset, "Resources/Config/feedback_url.json exists");
            string url = FeedbackLink.UrlFromJson(asset.text);
            Assert.IsTrue(FeedbackLink.Available(url), "CR-435: the closed-test feedback form is configured");
            StringAssert.StartsWith("https://docs.google.com/forms/", url);
        }

        private static string _dir;
        private readonly System.Collections.Generic.List<GameObject> _spawned = new System.Collections.Generic.List<GameObject>();

        private SettingsPresenter OpenSettings(string url)
        {
            _dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "MoDFeedback_" + System.Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(_dir);
            MyriadOfDragons.Save.SaveSystem.OverrideRootDirectoryForTests(_dir);
            MyriadOfDragons.Save.SaveSystem.ResetCurrentProfileForTests();
            FeedbackLink.UrlOverrideForTests = url;
            var go = new GameObject("FeedbackSettingsHost"); _spawned.Add(go);
            var p = go.AddComponent<SettingsPresenter>();
            p.Initialize(onBackToHome: null);
            return p;
        }

        private static bool HasFeedbackRow(SettingsPresenter p)
        {
            foreach (Transform t in p.CanvasObjectForTests.GetComponentsInChildren<Transform>(true)) if (t.name == "Btn_SendFeedback") return true;
            return false;
        }

        [TearDown]
        public void CleanUp()
        {
            FeedbackLink.UrlOverrideForTests = null;
            foreach (GameObject g in _spawned) if (g != null) Object.DestroyImmediate(g);
            _spawned.Clear();
            foreach (Canvas c in Object.FindObjectsOfType<Canvas>()) if (c != null) Object.DestroyImmediate(c.gameObject);
            MyriadOfDragons.Save.SaveSystem.ClearRootDirectoryOverride();
            MyriadOfDragons.Save.SaveSystem.ResetCurrentProfileForTests();
            if (_dir != null && System.IO.Directory.Exists(_dir)) System.IO.Directory.Delete(_dir, true);
        }

        [Test]
        public void Settings_ShowsSendFeedback_WhenTheUrlIsSet_AndHidesItWhenEmpty()
        {
            Assert.IsTrue(HasFeedbackRow(OpenSettings("https://docs.google.com/forms/d/e/abc/viewform")), "URL set: the Send feedback row exists");
            CleanUp();
            Assert.IsFalse(HasFeedbackRow(OpenSettings(string.Empty)), "URL empty: no row, no placeholder");
        }

        [Test]
        public void NoPersonalData_ThePlayerIdIsOnlyEverAHash_AndNothingElseIsAnAddressOrName()
        {
            const string id = "player-123";
            string hash = FeedbackLink.HashPlayerId(id);
            Assert.AreEqual(FeedbackLink.HashLength, hash.Length);
            StringAssert.DoesNotContain(id, hash);
            Assert.AreNotEqual(FeedbackLink.HashPlayerId("player-124"), hash, "different players, different hashes");
            Assert.AreEqual(hash, FeedbackLink.HashPlayerId(id), "stable for one player");
            Assert.AreEqual(string.Empty, FeedbackLink.HashPlayerId(string.Empty));

            string url = FeedbackLink.Build("https://forms.example.com/f/abc", Sample());
            string text = FeedbackLink.DiagnosticsText(Sample());
            foreach (string s in new[] { url, text })
            {
                StringAssert.DoesNotContain(id, s);
                StringAssert.DoesNotContain("@", s);
            }
        }

        [Test]
        public void TheClipboardText_CarriesTheSameFacts()
        {
            string text = FeedbackLink.DiagnosticsText(Sample());
            foreach (string fact in new[] { "0.1.0", "Pixel 8", "Android OS 15 / API-35", "pt-BR", Sample().PlayerHash }) StringAssert.Contains(fact, text);
        }

        [Test]
        public void TheTwoLabels_ExistInEverySupportedLanguage_AndTranslateAway_FromEnglish()
        {
            var en = StringTable.Parse(Resources.Load<TextAsset>("Localization/en").text);
            foreach (string key in new[] { "settings.send_feedback", "settings.copy_diagnostics" })
            {
                Assert.IsTrue(en.ContainsKey(key), "en " + key);
                foreach (string code in StringTable.Supported.Where(c => c != "en"))
                {
                    var table = StringTable.Parse(Resources.Load<TextAsset>("Localization/" + code).text);
                    Assert.IsTrue(table.ContainsKey(key) && !string.IsNullOrEmpty(table[key]), code + " " + key);
                    Assert.AreNotEqual(en[key], table[key], code + " " + key + " is translated");
                }
            }
        }
    }
}
